using System;
using System.Threading.Tasks;
using Microsoft.Owin;
using Rock.Model;
using System.Net;
using System.IO;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using com.bemaservices.MinistrySafe.Constants;
using Rock.Data;
using Rock.Security;

namespace com.bemaservices.MinistrySafe.Webhooks
{
    public class MinistrySafeMiddleware : OwinMiddleware
    {
        private enum WebhookAuthenticationStatus
        {
            NotConfigured,
            Authorized,
            Unauthorized,
            Misconfigured,
            InsecureTransport
        }

        public MinistrySafeMiddleware( OwinMiddleware next )
            : base( next )
        {
        }

        /// <inheritdoc/>
        public override async Task Invoke( IOwinContext context )
        {
            var path = context.Request.Uri.AbsolutePath;

            if ( !path.EndsWith( "/MinistrySafe.ashx", StringComparison.OrdinalIgnoreCase ) )
            {
                await Next.Invoke( context );
                return;
            }

            context.Response.ContentType = "text/plain";

            if ( !string.Equals( context.Request.Method, "POST", StringComparison.OrdinalIgnoreCase ) )
            {
                context.Response.StatusCode = ( int ) HttpStatusCode.NotImplemented;
                await context.Response.WriteAsync( "Invalid request type." );
                return;
            }

            var authenticatingWebhook = true;
            try
            {
                var authenticationStatus = AuthenticateWebhook( context.Request );
                if ( authenticationStatus == WebhookAuthenticationStatus.InsecureTransport )
                {
                    await SendHttpsRequired( context );
                    return;
                }

                if ( authenticationStatus == WebhookAuthenticationStatus.Misconfigured )
                {
                    ExceptionLogService.LogException(
                        new InvalidOperationException( "MinistrySafe webhook authentication requires a username and password. The username must not contain a colon." ),
                        null );
                    SendAuthenticationConfigurationError( context );
                    return;
                }

                if ( authenticationStatus == WebhookAuthenticationStatus.Unauthorized )
                {
                    SendNotAuthorized( context );
                    return;
                }

                authenticatingWebhook = false;

                string postedData;
                using ( var reader = new StreamReader( context.Request.Body ) )
                {
                    postedData = await reader.ReadToEndAsync();
                }

                string responseMessage;
                if ( !MinistrySafe.SaveWebhookResults( postedData, out responseMessage ) )
                {
                    context.Response.StatusCode = ( int ) HttpStatusCode.OK; // If not OK, the website will redirect to the error screen
                    await context.Response.WriteAsync( responseMessage );
                    return;
                }

                context.Response.StatusCode = ( int ) HttpStatusCode.OK;
            }
            catch ( Exception ex )
            {
                ExceptionLogService.LogException( ex, null );
                if ( authenticatingWebhook )
                {
                    SendAuthenticationConfigurationError( context );
                }
                else
                {
                    SendBadRequest( context );
                }
            }
        }

        private static WebhookAuthenticationStatus AuthenticateWebhook( IOwinRequest request )
        {
            using ( var rockContext = new RockContext() )
            {
                var settings = MinistrySafe.GetSettings( rockContext );
                if ( settings == null )
                {
                    return WebhookAuthenticationStatus.NotConfigured;
                }

                var username = settings
                    .Where( value => value.AttributeKey == MinistrySafeConstants.MINISTRYSAFE_ATTRIBUTE_WEBHOOK_USERNAME )
                    .Select( value => value.Value )
                    .FirstOrDefault();
                var encryptedPassword = settings
                    .Where( value => value.AttributeKey == MinistrySafeConstants.MINISTRYSAFE_ATTRIBUTE_WEBHOOK_PASSWORD )
                    .Select( value => value.Value )
                    .FirstOrDefault();

                var hasUsername = !string.IsNullOrEmpty( username );
                var hasPassword = !string.IsNullOrEmpty( encryptedPassword );
                var hasConfiguredCredentials = hasUsername || hasPassword;
                if ( hasConfiguredCredentials &&
                    ( !hasUsername || string.IsNullOrWhiteSpace( username ) || username.Contains( ":" ) || !hasPassword ) )
                {
                    return WebhookAuthenticationStatus.Misconfigured;
                }

                var authorizationHeader = request.Headers.Get( "Authorization" );
                var isSecureRequest = string.Equals( request.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase ) ||
                    IsForwardedFromHttps( request );
                if ( !isSecureRequest && ( hasConfiguredCredentials || !string.IsNullOrWhiteSpace( authorizationHeader ) ) )
                {
                    return WebhookAuthenticationStatus.InsecureTransport;
                }

                if ( !hasConfiguredCredentials )
                {
                    return WebhookAuthenticationStatus.NotConfigured;
                }

                var password = Encryption.DecryptString( encryptedPassword );
                if ( string.IsNullOrEmpty( password ) )
                {
                    return WebhookAuthenticationStatus.Misconfigured;
                }

                return HasValidBasicCredentials( authorizationHeader, username, password )
                    ? WebhookAuthenticationStatus.Authorized
                    : WebhookAuthenticationStatus.Unauthorized;
            }
        }

        private static bool HasValidBasicCredentials( string authorizationHeader, string expectedUsername, string expectedPassword )
        {
            AuthenticationHeaderValue authenticationHeader;
            if ( !AuthenticationHeaderValue.TryParse( authorizationHeader, out authenticationHeader ) ||
                !string.Equals( authenticationHeader.Scheme, "Basic", StringComparison.OrdinalIgnoreCase ) ||
                string.IsNullOrWhiteSpace( authenticationHeader.Parameter ) )
            {
                return false;
            }

            byte[] credentialBytes;
            try
            {
                credentialBytes = Convert.FromBase64String( authenticationHeader.Parameter );
            }
            catch ( FormatException )
            {
                return false;
            }

            string credentials;
            try
            {
                credentials = new UTF8Encoding( false, true ).GetString( credentialBytes );
            }
            catch ( DecoderFallbackException )
            {
                return false;
            }

            var separatorIndex = credentials.IndexOf( ':' );
            if ( separatorIndex < 0 )
            {
                return false;
            }

            var username = credentials.Substring( 0, separatorIndex );
            var password = credentials.Substring( separatorIndex + 1 );
            return string.Equals( username, expectedUsername, StringComparison.Ordinal ) &&
                string.Equals( password, expectedPassword, StringComparison.Ordinal );
        }

        private void SendNotAuthorized( IOwinContext context )
        {
            // ASP.NET forms authentication turns a 401 into a 302 to the login page, which a webhook sender may follow
            // and read as a successful delivery. Keep the 401 so the sender sees the credentials were refused.
            var httpContext = context.Get<System.Web.HttpContextBase>( typeof( System.Web.HttpContextBase ).FullName );
            if ( httpContext != null )
            {
                httpContext.Response.SuppressFormsAuthenticationRedirect = true;
            }

            context.Response.StatusCode = ( int ) HttpStatusCode.Unauthorized;
            context.Response.Headers.Set( "WWW-Authenticate", "Basic realm=\"MinistrySafe\"" );
            context.Response.ReasonPhrase = "Unauthorized.";
        }

        private void SendAuthenticationConfigurationError( IOwinContext context )
        {
            context.Response.StatusCode = ( int ) HttpStatusCode.InternalServerError;
            context.Response.ReasonPhrase = "Webhook authentication is not configured correctly.";
        }

        /// <summary>
        /// Determines whether a proxy or load balancer in front of Rock received the request over HTTPS.
        /// </summary>
        /// <remarks>
        /// When TLS ends at a proxy, Rock receives the request over HTTP and the proxy reports the original scheme
        /// in X-Forwarded-Proto. Rock trusts the same header when it decides whether its own cookies are secure
        /// (Rock.Security.Authorization). A client can send the header itself, but that only matters to someone who
        /// already has the webhook credentials, and a proxy overwrites it for requests that reached it over HTTP.
        /// With several proxies the first value is the scheme the original caller used.
        /// </remarks>
        /// <param name="request">The request.</param>
        /// <returns><c>true</c> if the forwarded scheme is HTTPS; otherwise <c>false</c>.</returns>
        private static bool IsForwardedFromHttps( IOwinRequest request )
        {
            var forwardedProto = request.Headers.Get( "X-Forwarded-Proto" );
            if ( string.IsNullOrWhiteSpace( forwardedProto ) )
            {
                return false;
            }

            var originalProto = forwardedProto.Split( ',' )[0].Trim();
            return string.Equals( originalProto, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase );
        }

        private async Task SendHttpsRequired( IOwinContext context )
        {
            context.Response.StatusCode = ( int ) HttpStatusCode.Forbidden;
            context.Response.ReasonPhrase = "HTTPS is required for webhook authentication.";
            await context.Response.WriteAsync( "HTTPS is required for webhook authentication." );
        }

        private void SendBadRequest( IOwinContext context, string addlInfo = "" )
        {
            context.Response.StatusCode = ( int ) HttpStatusCode.BadRequest;
            context.Response.ReasonPhrase = "Request is invalid or malformed. " + addlInfo;
        }
    }
}

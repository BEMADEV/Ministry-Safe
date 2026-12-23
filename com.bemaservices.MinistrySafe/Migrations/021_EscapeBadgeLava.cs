// Copyright by BEMA Software Services
//
// Licensed under the Rock Community License (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
// <http://www.rockrms.com/license>
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
//
using System.Linq;

using Rock.Plugin;

namespace com.bemaservices.MinistrySafe.Migrations
{
    /// <summary>
    /// Encodes the tooltip in the MinistrySafe Background Check Badge, so a person's nick name can't add attributes to
    /// the badge's markup (RSA-0115-013).
    /// </summary>
    [MigrationNumber( 21, "1.18.0" )]
    public class EscapeBadgeLava : Migration
    {
        private const string BackgroundCheckBadgeGuid = "44FE66BE-C43F-43C7-AA8E-5209926C9945";
        private const string BadgeLavaAttributeGuid = "01C9BA59-D8D4-4137-90A6-B3C06C70BBC3";
        private const string ShippedTooltipAttribute = "data-original-title='{{ tooltipText }}'";
        private const string EscapedTooltipAttribute = "data-original-title=\"{{ tooltipText | Escape }}\"";

        /// <summary>
        /// The commands to run to migrate plugin to the specific version
        /// </summary>
        public override void Up()
        {
            var currentLava = SqlScalar( $@"
                SELECT av.[Value]
                FROM [AttributeValue] av
                INNER JOIN [Attribute] a ON a.[Id] = av.[AttributeId]
                INNER JOIN [Badge] b ON b.[Id] = av.[EntityId]
                WHERE a.[Guid] = '{BadgeLavaAttributeGuid}'
                    AND b.[Guid] = '{BackgroundCheckBadgeGuid}'" ) as string;

            // Only a badge that still has the shipped Lava is updated, so a church's own changes are kept.
            if ( currentLava == null || RemoveWhitespace( currentLava ) != RemoveWhitespace( NewStatuses.BackgroundCheckBadgeLava ) )
            {
                return;
            }

            RockMigrationHelper.AddBadgeAttributeValue(
                BackgroundCheckBadgeGuid,
                BadgeLavaAttributeGuid,
                NewStatuses.BackgroundCheckBadgeLava.Replace( ShippedTooltipAttribute, EscapedTooltipAttribute ) );
        }

        /// <summary>
        /// The commands to undo a migration from a specific version
        /// </summary>
        public override void Down()
        {
        }

        /// <summary>
        /// Removes all whitespace, so line endings and indentation don't stop a match.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The value without whitespace.</returns>
        private static string RemoveWhitespace( string value )
        {
            return new string( value.Where( c => !char.IsWhiteSpace( c ) ).ToArray() );
        }
    }
}

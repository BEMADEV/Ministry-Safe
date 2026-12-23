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
using Rock;
using Rock.Model;
using Rock.Plugin;
using Rock.Security;

namespace com.bemaservices.MinistrySafe.Migrations
{
    /// <summary>
    /// Limits viewing the MinistrySafe background check person attributes to Administrators and Safety &amp; Security
    /// (RSA-0115-014).
    /// </summary>
    [MigrationNumber( 23, "1.18.0" )]
    public class PersonAttributeViewSecurity : Migration
    {
        /// <summary>
        /// The commands to run to migrate plugin to the specific version
        /// </summary>
        public override void Up()
        {
            // MinistrySafe Background Check Status
            SecureAttribute( "16753CA6-A943-42F2-B7B5-C6A5DC8A397A", "45E56B67-2E5A-4266-A669-E1F9E4683F2C", "40CC832A-E983-4817-A20D-8F392A8006B1", "16878053-0558-4C0E-A3DF-68DC05A96829" );

            // Request Initiated Date
            SecureAttribute( "31BBAADD-D121-4B2D-882A-B8DDDE2CE334", "A033FCCE-9803-432A-AC58-DB722CFA3317", "B97622F5-2778-4A37-BAEE-4F4C14125277", "D51DB3CF-84DA-44CD-BB3B-C721A57BB5F7" );

            // Request Approved Date
            SecureAttribute( "DFD6B5BC-F509-4E2D-AA10-8C9682EF516B", "85BBAA17-11B1-4124-A44E-0453DEE6232D", "1E6A907A-9DD3-4515-8C0E-4594CA4B850C", "33958F52-11C7-475F-832D-E2BC0B907EF8" );
        }

        /// <summary>
        /// The commands to undo a migration from a specific version
        /// </summary>
        public override void Down()
        {
        }

        /// <summary>
        /// Allows View for Administrators and Safety &amp; Security and denies it for everyone else, unless the attribute
        /// already has View rules, which a church set and keeps.
        /// </summary>
        /// <param name="attributeGuid">The attribute unique identifier.</param>
        /// <param name="administratorsAuthGuid">The unique identifier of the Administrators rule.</param>
        /// <param name="safetySecurityAuthGuid">The unique identifier of the Safety &amp; Security rule.</param>
        /// <param name="allUsersAuthGuid">The unique identifier of the All Users rule.</param>
        private void SecureAttribute( string attributeGuid, string administratorsAuthGuid, string safetySecurityAuthGuid, string allUsersAuthGuid )
        {
            var existingViewRuleCount = SqlScalar( $@"
                SELECT COUNT(*)
                FROM [Auth] au
                INNER JOIN [EntityType] et ON et.[Id] = au.[EntityTypeId]
                INNER JOIN [Attribute] a ON a.[Id] = au.[EntityId]
                WHERE et.[Name] = 'Rock.Model.Attribute'
                    AND a.[Guid] = '{attributeGuid}'
                    AND au.[Action] = '{Authorization.VIEW}'" ).ToStringSafe().AsInteger();

            if ( existingViewRuleCount > 0 )
            {
                return;
            }

            RockMigrationHelper.AddSecurityAuthForAttribute( attributeGuid, 0, Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, 0, administratorsAuthGuid );
            RockMigrationHelper.AddSecurityAuthForAttribute( attributeGuid, 1, Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_SAFETY_SECURITY, 0, safetySecurityAuthGuid );
            RockMigrationHelper.AddSecurityAuthForAttribute( attributeGuid, 2, Authorization.VIEW, false, null, SpecialRole.AllUsers.ConvertToInt(), allUsersAuthGuid );
        }
    }
}

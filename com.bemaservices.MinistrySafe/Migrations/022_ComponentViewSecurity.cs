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
    /// Limits viewing MinistrySafe background check reports to Administrators and Safety &amp; Security, as Rock does for
    /// Checkr (RSA-0115-005).
    /// </summary>
    [MigrationNumber( 22, "1.18.0" )]
    public class ComponentViewSecurity : Migration
    {
        private const string ComponentEntityTypeName = "com.bemaservices.MinistrySafe.MinistrySafe";

        /// <summary>
        /// The commands to run to migrate plugin to the specific version
        /// </summary>
        public override void Up()
        {
            var existingViewRuleCount = SqlScalar( $@"
                SELECT COUNT(*)
                FROM [Auth] au
                INNER JOIN [EntityType] et ON et.[Id] = au.[EntityTypeId]
                WHERE et.[Name] = '{ComponentEntityTypeName}'
                    AND au.[EntityId] = 0
                    AND au.[Action] = '{Authorization.VIEW}'" ).ToStringSafe().AsInteger();

            // A church that already set its own View rules keeps them.
            if ( existingViewRuleCount > 0 )
            {
                return;
            }

            RockMigrationHelper.AddSecurityAuthForEntityType( ComponentEntityTypeName, 0, Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_ADMINISTRATORS, 0, "E817A343-FEB2-4BC2-AD1D-8ED49153C976" );
            RockMigrationHelper.AddSecurityAuthForEntityType( ComponentEntityTypeName, 1, Authorization.VIEW, true, Rock.SystemGuid.Group.GROUP_SAFETY_SECURITY, 0, "E9D2E0E4-0DFA-452E-8574-1C7DD6710632" );
            RockMigrationHelper.AddSecurityAuthForEntityType( ComponentEntityTypeName, 2, Authorization.VIEW, false, null, SpecialRole.AllUsers.ConvertToInt(), "02F7857A-F288-4DC7-AE0D-F3D1182B7D95" );
        }

        /// <summary>
        /// The commands to undo a migration from a specific version
        /// </summary>
        public override void Down()
        {
        }
    }
}

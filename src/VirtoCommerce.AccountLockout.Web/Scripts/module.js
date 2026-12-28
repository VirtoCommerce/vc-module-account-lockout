var moduleName = 'VirtoCommerce.AccountLockout';

if (AppDependencies !== undefined) {
    AppDependencies.push(moduleName);
}

angular.module(moduleName, [])
    .config(['$stateProvider',
        function ($stateProvider) {
            $stateProvider
                .state('workspace.AccountLockoutState', {
                    url: '/account-lockout',
                    templateUrl: '$(Platform)/Scripts/common/templates/home.tpl.html',
                    controller: [
                        'platformWebApp.bladeNavigationService',
                        function (bladeNavigationService) {
                            var newBlade = {
                                id: 'accountLockoutLocked',
                                mode: 'locked',
                                controller: 'VirtoCommerce.AccountLockout.inactiveUsersListController',
                                template: 'Modules/$(VirtoCommerce.AccountLockout)/Scripts/blades/inactive-users-list.html',
                                isClosingDisabled: true,
                            };
                            bladeNavigationService.showBlade(newBlade);
                        }
                    ]
                });
        }
    ])
    .run(['platformWebApp.mainMenuService', '$state',
        function (mainMenuService, $state) {
            var menuItem = {
                path: 'browse/account-lockout',
                icon: 'fas fa-user-lock',
                title: 'account-lockout.main-menu-title',
                priority: 100,
                action: function () { $state.go('workspace.AccountLockoutState'); },
                permission: 'account-lockout:access',
            };
            mainMenuService.addMenuItem(menuItem);
        }
    ]);

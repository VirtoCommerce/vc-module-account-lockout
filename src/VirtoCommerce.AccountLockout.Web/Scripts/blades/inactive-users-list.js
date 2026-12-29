angular.module('VirtoCommerce.AccountLockout')
    .controller('VirtoCommerce.AccountLockout.inactiveUsersListController', [
        '$scope', 'VirtoCommerce.AccountLockout.webApi', 'platformWebApp.bladeNavigationService', 'platformWebApp.bladeUtils', 'platformWebApp.uiGridHelper',
        function ($scope, api, bladeNavigationService, bladeUtils, uiGridHelper) {
            var blade = $scope.blade;
            var isUpcoming = blade.mode === 'upcoming';

            blade.headIcon = isUpcoming ? 'fas fa-hourglass-half' : 'fas fa-user-lock';
            blade.title = isUpcoming ? 'account-lockout.blades.upcoming.title' : 'account-lockout.blades.locked.title';
            blade.subtitle = isUpcoming ? 'account-lockout.blades.upcoming.subtitle' : 'account-lockout.blades.locked.subtitle';
            $scope.isUpcoming = isUpcoming;
            $scope.uiGridConstants = uiGridHelper.uiGridConstants;

            var filter = $scope.filter = { lockWithinDays: isUpcoming ? 30 : undefined };

            filter.criteriaChanged = function () {
                if ($scope.pageSettings.currentPage > 1) {
                    $scope.pageSettings.currentPage = 1;
                } else {
                    blade.refresh();
                }
            };

            function getSearchCriteria() {
                return {
                    storeId: filter.storeId || undefined,
                    userType: filter.userType || undefined,
                    lockWithinDays: isUpcoming && filter.lockWithinDays ? filter.lockWithinDays : undefined,
                    skip: ($scope.pageSettings.currentPage - 1) * $scope.pageSettings.itemsPerPageCount,
                    take: $scope.pageSettings.itemsPerPageCount,
                };
            }

            blade.refresh = function () {
                blade.isLoading = true;
                var search = isUpcoming ? api.searchUpcoming : api.searchLocked;

                search(getSearchCriteria(), function (data) {
                    blade.currentEntities = data.results;
                    $scope.pageSettings.totalItems = data.totalCount;
                    blade.isLoading = false;
                }, function (error) {
                    bladeNavigationService.setError('Error ' + error.status, blade);
                });
            };

            $scope.selectNode = function (node) {
                $scope.selectedNodeId = node.userId;

                bladeNavigationService.showBlade({
                    id: 'accountLockoutUser',
                    data: { id: node.userId, userName: node.userName },
                    title: node.userName,
                    controller: 'platformWebApp.accountDetailController',
                    template: '$(Platform)/Scripts/app/security/blades/account-detail.tpl.html',
                }, blade);
            };

            function openList(id, mode) {
                bladeNavigationService.showBlade({
                    id: id,
                    mode: mode,
                    controller: 'VirtoCommerce.AccountLockout.inactiveUsersListController',
                    template: 'Modules/$(VirtoCommerce.AccountLockout)/Scripts/blades/' + mode + '-users-list.html',
                }, blade);
            }

            blade.toolbarCommands = [
                {
                    name: 'platform.commands.refresh', icon: 'fa fa-refresh',
                    executeMethod: blade.refresh,
                    canExecuteMethod: function () { return true; },
                },
            ];

            if (!isUpcoming) {
                blade.toolbarCommands.push(
                    {
                        name: 'account-lockout.commands.upcoming', icon: 'fas fa-hourglass-half',
                        executeMethod: function () { openList('accountLockoutUpcoming', 'upcoming'); },
                        canExecuteMethod: function () { return true; },
                    },
                    {
                        name: 'account-lockout.commands.journal', icon: 'fa fa-list',
                        executeMethod: function () {
                            bladeNavigationService.showBlade({
                                id: 'accountLockoutJournal',
                                controller: 'VirtoCommerce.AccountLockout.lockoutJournalListController',
                                template: 'Modules/$(VirtoCommerce.AccountLockout)/Scripts/blades/lockout-journal-list.html',
                            }, blade);
                        },
                        canExecuteMethod: function () { return true; },
                    });
            }

            $scope.setGridOptions = function (gridOptions) {
                uiGridHelper.initialize($scope, gridOptions, function (gridApi) {
                    $scope.gridApi = gridApi;
                });
                bladeUtils.initializePagination($scope);
            };
        }]);

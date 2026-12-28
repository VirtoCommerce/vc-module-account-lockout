angular.module('VirtoCommerce.AccountLockout')
    .controller('VirtoCommerce.AccountLockout.lockoutJournalListController', [
        '$scope', 'VirtoCommerce.AccountLockout.webApi', 'platformWebApp.bladeNavigationService', 'platformWebApp.bladeUtils', 'platformWebApp.uiGridHelper',
        function ($scope, api, bladeNavigationService, bladeUtils, uiGridHelper) {
            var blade = $scope.blade;
            blade.headIcon = 'fa fa-list';
            blade.title = 'account-lockout.blades.journal.title';
            blade.subtitle = 'account-lockout.blades.journal.subtitle';
            $scope.uiGridConstants = uiGridHelper.uiGridConstants;

            var filter = $scope.filter = {};
            filter.eventTypes = ['WarningSent', 'Locked', 'Unlocked', 'Skipped'];

            filter.criteriaChanged = function () {
                if ($scope.pageSettings.currentPage > 1) {
                    $scope.pageSettings.currentPage = 1;
                } else {
                    blade.refresh();
                }
            };

            function getSearchCriteria() {
                return {
                    userId: filter.userId || undefined,
                    storeId: filter.storeId || undefined,
                    eventTypes: filter.eventType ? [filter.eventType] : undefined,
                    sort: uiGridHelper.getSortExpression($scope),
                    skip: ($scope.pageSettings.currentPage - 1) * $scope.pageSettings.itemsPerPageCount,
                    take: $scope.pageSettings.itemsPerPageCount,
                };
            }

            blade.refresh = function () {
                blade.isLoading = true;

                api.searchJournal(getSearchCriteria(), function (data) {
                    blade.currentEntities = data.results;
                    $scope.pageSettings.totalItems = data.totalCount;
                    blade.isLoading = false;
                }, function (error) {
                    bladeNavigationService.setError('Error ' + error.status, blade);
                });
            };

            blade.toolbarCommands = [
                {
                    name: 'platform.commands.refresh', icon: 'fa fa-refresh',
                    executeMethod: blade.refresh,
                    canExecuteMethod: function () { return true; },
                },
            ];

            $scope.setGridOptions = function (gridOptions) {
                uiGridHelper.initialize($scope, gridOptions, function (gridApi) {
                    $scope.gridApi = gridApi;
                    uiGridHelper.bindRefreshOnSortChanged($scope);
                });
                bladeUtils.initializePagination($scope);
            };
        }]);

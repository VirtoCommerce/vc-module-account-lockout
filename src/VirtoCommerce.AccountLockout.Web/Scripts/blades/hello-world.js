angular.module('VirtoCommerce.AccountLockout')
    .controller('VirtoCommerce.AccountLockout.helloWorldController', ['$scope', 'VirtoCommerce.AccountLockout.webApi', function ($scope, api) {
        var blade = $scope.blade;
        blade.title = 'Account Lockout';

        blade.refresh = function () {
            api.get(function (data) {
                blade.title = 'account-lockout.blades.hello-world.title';
                blade.data = data.result;
                blade.isLoading = false;
            });
        };

        blade.refresh();
    }]);

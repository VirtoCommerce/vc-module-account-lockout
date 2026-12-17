angular.module('VirtoCommerce.AccountLockout')
    .factory('VirtoCommerce.AccountLockout.webApi', ['$resource', function ($resource) {
        return $resource('api/account-lockout');
    }]);

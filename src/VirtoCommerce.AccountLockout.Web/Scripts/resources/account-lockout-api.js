angular.module('VirtoCommerce.AccountLockout')
    .factory('VirtoCommerce.AccountLockout.webApi', ['$resource', function ($resource) {
        return $resource('api/account-lockout', {}, {
            searchLocked: { method: 'POST', url: 'api/account-lockout/locked/search' },
            searchUpcoming: { method: 'POST', url: 'api/account-lockout/upcoming/search' },
            searchJournal: { method: 'POST', url: 'api/account-lockout/journal/search' },
        });
    }]);

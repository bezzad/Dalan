## ADDED Requirements

### Requirement: SITE-66 The proxy login is explained and answers APIs with JSON
"Visitors log in with Dalan first" (SITE-26) SHALL stay off until the owner turns it on, and its switch SHALL say that it puts every page and API of the host behind Dalan's login and that an app using Login with Dalan itself does not need it. When on, a request that does not ask for a page SHALL get 401 JSON `{"error":"login_required","login_url":…}`, never a redirect or HTML.

#### Scenario: An API call behind the proxy login
- **GIVEN** `shop` requires login
- **WHEN** a script calls `GET https://shop.dalans.ir/api/items` with `Accept: application/json` and no login cookie
- **THEN** it gets 401 with `Content-Type: application/json` and `"error":"login_required"`, and the site never sees it
- **AND** a POST with no `Accept` gets the same 401 JSON
- **AND** a browser that opens `/cart` is still sent to Dalan's login

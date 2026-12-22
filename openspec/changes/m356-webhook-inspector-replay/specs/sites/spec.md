## ADDED Requirements

### Requirement: SITE-68 Inspect the requests of a site
A site's owner MAY turn on the inspector of the site; it SHALL be off at the start. While it is on, the server SHALL keep in memory only, for the last `Sites:InspectorRequests` requests and at most `Sites:InspectorHours`, the query, the headers, the body and the answer, each body up to `Sites:InspectorBodyKb` and marked when cut. The values of `Authorization`, `Cookie` and `Set-Cookie` SHALL be hidden. Only the owner SHALL read them. Turning it off or deleting the site SHALL forget them.

#### Scenario: A webhook is seen
- **GIVEN** the inspector of `shop` is on
- **WHEN** `POST /hook?id=7` comes with a JSON body and the app answers 500
- **THEN** the owner sees the query, the headers, the body and the 500 answer, and another builder gets 404

#### Scenario: Off
- **GIVEN** the inspector was never turned on
- **WHEN** a request comes
- **THEN** no query, header or body of it is kept

### Requirement: SITE-69 Send a kept request again
The owner SHALL be able to send a request kept by SITE-68 to the home computer again, with the same method, path, query, headers and body. It SHALL be a new line in the list, marked as sent again, and SHALL follow the site's limits. A request whose body was cut SHALL NOT be sent again.

#### Scenario: Send again
- **GIVEN** a kept `POST /hook`
- **WHEN** the owner presses Send again
- **THEN** the app gets the same request once more, and the list shows the new answer

#### Scenario: Cut body
- **GIVEN** a kept request whose body was cut
- **WHEN** the owner asks to send it again
- **THEN** the answer is 409 `body_cut` and the app gets nothing

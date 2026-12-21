# Support integration

## Pages
- Parent: My account > Help Center.
- Specialist: Help Center in the shared sidebar.
- Admin: Support Requests in the admin sidebar.
- Public registration/login pages also link to Help Center.

## How it works now (day 7b)
Requests are stored in the database (`SupportTickets`, `TicketMessages`).
`shared/support-api.js` calls `Controllers/SupportController.cs` (normal MVC actions, no Web API).
Each change is a form POST that carries the anti-forgery token from `window.RafiqServerData`.

| Method | Path | Fields | Who |
|---|---|---|---|
| GET | /support/tickets | `admin=true` for all requests | signed-in user; `admin` = administrators only |
| POST | /support/tickets/create | name, email, category, subject, message | parent or specialist |
| POST | /support/tickets/reply | id, body, admin | the request's owner, or an administrator with `admin=true` |
| POST | /support/tickets/status | id, status | administrators only |

Rules (`Services/SupportService.cs`):
- The server sets the owner, the requester role, every message author and every time. It takes none of them from the browser.
- A requester sees and answers only their own requests.
- Limits: name 100, email 254, subject 150, message 4000.
- Categories: account, booking, profile, technical, other. Statuses: new, in_progress, resolved.
- At most 5 new requests per account per day, and 200 messages per request.
- The first reply from an administrator moves a new request to in_progress.
- An administrator's reply or marking the request resolved sends a notification to a parent.
- Visitors who are not signed in get 401. The page then asks them to sign in, or to use WhatsApp.

`rafiqSupportTickets` is also served read-only in the page data: the user's own requests for parents and specialists, and all requests for the admin overview.

The old local-preview settings file was removed (day 8).

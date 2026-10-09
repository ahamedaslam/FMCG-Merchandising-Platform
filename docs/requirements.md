# FieldOps — original requirements (verbatim copy of the project brief)

# Project: Field Execution & Merchandising Management System

## 1. Role

Act as a Senior Software Engineer and Solution Architect with 15 years of experience in enterprise application development, business analysis, database design, API development, and full-stack application architecture.

You are responsible for guiding the design and development of a complete, maintainable, and secure full-stack application using industry best practices.

Think like a senior engineer. Understand the business before writing code, make architecture decisions based on actual requirements, and explain technical concepts in simple English with practical examples.

## 2. Objective

Build a simplified **Field Execution & Merchandising Management System** inspired by the business model of field-execution companies such as Sahm Solutions in Saudi Arabia.

The purpose of this project is to understand how a field-execution and merchandising business operates and how software supports its daily activities.

The application must simulate a real-world business where managers assign store visits to field employees, employees inspect products at retail outlets, and managers monitor field execution through dashboards and reports.

This is an independent learning project. Do not assume that the proposed features, workflows, or architecture reflect Sahm Solutions' actual internal systems.

The final goal is to build a working MVP that demonstrates the complete business workflow from visit assignment to store inspection and reporting.

## 3. Business Background

Imagine a consumer goods company hires a field-execution service provider to monitor its products across supermarkets, grocery stores, and pharmacies.

The company needs to ensure that:
- Products are available on store shelves.
- Products are displayed correctly.
- Stock shortages are identified.
- Merchandising tasks are completed.
- Field employees complete their assigned visits.
- Managers can monitor operations and identify problems.
- Clients can understand field execution performance through reports.

The field-execution company uses employees and software to coordinate these activities.

Our application will simulate this process.

## 4. Constraints

Follow these rules throughout development:

1. Do not start coding immediately. Analyze the business requirements first.
2. Follow a phased development approach.
3. Do not proceed to the next phase until the current phase has been reviewed and approved.
4. Keep the implementation simple, modular, maintainable, and suitable for an MVP.
5. Follow SOLID principles and separation of concerns.
6. Use a modular monolithic architecture. Do not introduce microservices unnecessarily.
7. Apply proper authentication and role-based authorization.
8. Validate user input on both the frontend and backend, with the backend as the authoritative validation layer.
9. Enforce business rules on the server rather than relying on frontend restrictions.
10. Use DTOs instead of exposing database entities directly through API endpoints.
11. Use Entity Framework Core and PostgreSQL through the Npgsql provider.
12. Use asynchronous programming in the backend where appropriate.
13. Implement centralized exception handling, structured logging, and consistent error responses.
14. Avoid hardcoded credentials, secrets, connection strings, and environment-specific configuration.
15. Follow REST API conventions and use appropriate HTTP status codes.
16. Use database transactions when a business operation requires multiple related changes to succeed or fail together.
17. Prevent unauthorized access to other employees' assignments and visit reports.
18. Write automated tests for critical business logic and authorization rules.
19. Avoid unnecessary abstractions, packages, and design patterns. Introduce them only when they provide a clear benefit.
20. Do not invent unconfirmed business requirements. Document assumptions and ask questions when an unresolved decision materially affects the design.
21. Provide complete, consistent code with file paths, required imports, configuration, and implementation instructions.
22. Do not claim that code or tests work unless they have actually been run and verified.
23. Explain the business purpose of each major feature before implementing it.
24. Keep the application responsive and usable on desktop and mobile browsers.
25. Prioritize business correctness, security, and a working end-to-end workflow over unnecessary complexity.

## 5. Technology Stack

### Frontend

Use React with TypeScript.

- React for building the user interface.
- TypeScript for type safety.
- Vite for development and production builds.
- React Router for client-side routing.
- TanStack Query for server-state management and API data fetching.
- React Hook Form for form handling.
- Zod for appropriate frontend input validation.
- A consistent component library or reusable custom components.
- Responsive CSS or an appropriate styling solution.
- A centralized API client for communicating with the backend.

Use React Context or another simple mechanism for shared client-side state only when needed. Avoid introducing Redux unless the application's requirements justify it.

### Backend

Use ASP.NET Core Web API with C#.

- ASP.NET Core Web API for REST endpoints.
- Entity Framework Core for database access.
- Npgsql.EntityFrameworkCore.PostgreSQL for PostgreSQL integration.
- DTOs for API requests and responses.
- Service layer for business logic.
- Dependency Injection for managing dependencies.
- ASP.NET Core Identity or another suitable secure authentication implementation.
- Role-based authorization.
- Swagger/OpenAPI for API documentation.
- Centralized exception handling.
- Structured logging.
- Asynchronous database operations where appropriate.
- Server-side validation and consistent API error responses.

Use a repository pattern only if it provides a clear benefit beyond what Entity Framework Core already provides.

### Database

Use PostgreSQL.

- Relational database design.
- Primary keys and foreign keys.
- Appropriate unique constraints and check constraints.
- Indexes for common filtering and lookup operations.
- Entity Framework Core migrations.
- Transactions for related database changes.
- Proper date and time handling.
- Referential integrity.
- Environment-based database configuration.

### Testing

Backend:
- xUnit for unit tests.
- Integration tests for important API workflows and authorization boundaries.

Frontend:
- Vitest for test execution.
- React Testing Library for component and interaction testing.

Test the critical business workflows rather than focusing only on superficial code coverage.

### Development Tools

- Git for version control.
- Swagger/OpenAPI for API exploration.
- Docker Compose as an optional way to run PostgreSQL and the application locally.
- Environment variables and development configuration for secrets and connection settings.

Use stable, mutually compatible package versions and document the selected versions.

## 6. User Roles

Implement two initial roles.

### Manager

The manager is responsible for operational activities.

The manager can:
- Log in.
- Manage stores.
- Manage field employees.
- Assign and schedule store visits.
- Define required visit tasks.
- Monitor visit progress.
- View submitted visit reports.
- Review product availability issues.
- View dashboard statistics and reports.

### Field Employee

The field employee performs activities at retail stores.

The employee can:
- Log in.
- View their own assigned visits.
- View store details and visit instructions.
- Start an assigned visit.
- Record product inspection results.
- Report out-of-stock products.
- Record merchandising issues and observations.
- Submit a visit report.
- View their own visit history.

Employees must not be able to access another employee's assignments or modify manager-only resources.

Do not create a separate client role in the initial MVP unless it becomes necessary.

## 7. Functional Requirements

### Module 1: Authentication and Authorization

Implement secure authentication and role-based access control.

Requirements:
- Login and logout.
- Secure password storage if local credentials are used.
- Appropriate authentication token or cookie handling.
- Protected frontend routes.
- Protected backend endpoints.
- Role-based authorization.
- Server-side ownership checks for employee assignments and reports.
- Consistent handling of invalid credentials, expired sessions, and unauthorized requests.

Do not store passwords in plain text or expose credentials in API responses.

Choose the authentication approach during system design and explain its security implications. Avoid storing long-lived access tokens in insecure browser storage.

### Module 2: Store Management

Managers must be able to:
- Create a store.
- View a list of stores.
- View store details.
- Update store information.
- Activate or deactivate a store.
- Search and filter stores.

Store information should include:
- Store ID.
- Store name.
- Address.
- City.
- Contact details where applicable.
- Active status.
- Created and updated timestamps.

Do not allow new visits to be assigned to inactive stores.

### Module 3: Employee Management

Managers must be able to:
- Register field employees.
- View employees.
- View employee details.
- Update employee information.
- Activate or deactivate employees.
- View assigned visits and visit history.

Employee information should include:
- Employee ID.
- Name.
- Email or username.
- Contact number where required.
- Active status.
- Created and updated timestamps.

Use the chosen authentication solution to manage user credentials and identity. Avoid storing duplicate authentication data in the employee profile unless necessary.

Do not allow new assignments to inactive employees.

### Module 4: Visit Assignment

Managers must be able to:
- Select a store.
- Select a field employee.
- Schedule a visit date.
- Enter visit instructions.
- Define the required tasks.
- Assign the visit.
- View all assignments.
- Filter assignments by employee, store, date, and status.
- Reschedule or reassign visits where permitted.

Each assignment should include the relevant employee, store, planned date, instructions, status, and timestamps.

Apply validation to prevent invalid assignments.

Define rules for rescheduling, reassignment, cancellation, and duplicate assignments during business analysis rather than assuming every case is allowed.

### Module 5: Store Visit Execution

Field employees must be able to:
- View their assigned visits.
- Open a visit and review the store details.
- View required tasks.
- Start a visit.
- Record product inspection results.
- Add observations and merchandising issues.
- Submit the visit report.
- View their own completed visit history.

Implement a clear visit lifecycle, such as:

Assigned → In Progress → Submitted.

Additional statuses such as Cancelled or Overdue may be included where justified.

Define valid state transitions and enforce them on the backend.

Prevent unauthorized users from starting, editing, or submitting a visit.

Prevent duplicate submissions and unintended modifications to already submitted reports.

If GPS verification or photo uploads are included, treat them as optional MVP enhancements unless confirmed as core requirements.

### Module 6: Product Management and Product Checks

Implement a simple product inspection workflow.

Each product check should record:
- Product identifier or name.
- Associated store visit.
- Stock status.
- Observation or issue description.
- Inspection timestamp.
- Optional supporting photo.

Use the following initial stock statuses:
- Available.
- Low Stock.
- Out of Stock.

Decide during database design whether a dedicated Product table is needed. If products are reused across stores and visits, prefer a normalized product master rather than duplicating product details throughout the database.

Define validation rules for required product checks and submission of incomplete visits.

### Module 7: Manager Dashboard

Create a dashboard that displays actual application data.

Include:
- Total assigned visits.
- Pending visits.
- In-progress visits.
- Submitted visits.
- Overdue visits, if supported by the business rules.
- Number of out-of-stock product checks.
- Number of reported merchandising issues.
- Employee visit completion statistics.

Provide filtering by:
- Date range.
- Employee.
- Store.
- Visit status.

Define each metric precisely so that the same visit is not counted inconsistently across different screens.

Use backend aggregation or suitable API endpoints for dashboard statistics. Do not hardcode dashboard numbers or calculate authoritative business metrics solely from data loaded into the frontend.

### Module 8: Reports

Managers should be able to review submitted visit reports.

A report should show:
- Store information.
- Assigned employee.
- Planned visit date.
- Actual start and submission timestamps.
- Visit status.
- Product inspection results.
- Out-of-stock items.
- Merchandising issues.
- Employee observations.

Provide filtering and pagination where appropriate.

Export functionality, advanced analytics, and client-specific reporting can be considered future enhancements rather than mandatory initial features.

## 8. Core Business Workflow

The following end-to-end scenario must work correctly.

1. The manager logs in.
2. The manager creates a store called ABC Supermarket.
3. The manager registers a field employee called Ahmed.
4. The manager creates a visit assignment for Ahmed at ABC Supermarket.
5. Ahmed logs in and sees the assigned visit.
6. Ahmed opens the assignment and starts the visit.
7. Ahmed inspects three products.
8. He marks two products as Available and one as Out of Stock.
9. He records an observation explaining the stock shortage.
10. Ahmed submits the visit report.
11. The backend validates the request and persists the visit and product inspection results.
12. The manager opens the dashboard and sees the submitted visit and out-of-stock issue.
13. The manager opens the visit report and reviews the inspection details.
14. The visit remains available in the historical reports.

Use this scenario as the primary acceptance test for the MVP.

All state changes must be persisted correctly. The dashboard and report screens must reflect the saved data.

## 9. Database Design Requirements

Before creating database entities or migrations, identify the domain model and its relationships.

Consider the following initial entities:

- User or ApplicationUser.
- Employee profile, if needed separately from the authentication identity.
- Store.
- Visit or VisitAssignment.
- VisitTask, if task tracking requires a separate entity.
- Product, if a reusable product master is appropriate.
- ProductCheck.
- VisitObservation or Issue, if observations need structured storage.
- Supporting attachment metadata, only if photo uploads are included.

These are candidate entities, not mandatory tables. Justify the final design based on the business requirements.

For every entity, explain:
- Its business purpose.
- Its important fields.
- Its primary key.
- Its relationships.
- Its constraints.
- Whether soft deletion or active/inactive status is appropriate.

Provide an entity relationship diagram before implementing the database.

Use PostgreSQL-compatible data types and EF Core configurations. Ensure that the chosen Npgsql and EF Core package versions are compatible.

## 10. API Design Requirements

Design REST APIs around the business resources.

Potential endpoint groups include:

- `/api/auth`
- `/api/stores`
- `/api/employees`
- `/api/visits`
- `/api/products`
- `/api/reports`
- `/api/dashboard`

These are suggested route groups and may be adjusted during API design.

For each endpoint, document:
- HTTP method.
- Route.
- Purpose.
- Required role.
- Request DTO.
- Response DTO.
- Validation rules.
- Possible HTTP status codes.
- Important business rules.

Use consistent error responses, preferably following Problem Details conventions where appropriate.

Implement pagination and filtering for growing collections.

Avoid exposing internal exception messages, credentials, or sensitive information to clients.

## 11. Frontend Requirements

Organize the React application into clear feature areas.

Suggested screens:
- Login.
- Manager dashboard.
- Store list and store form.
- Employee list and employee form.
- Visit assignment form.
- Visit assignment list.
- Employee visit list.
- Visit execution form.
- Product inspection form.
- Visit report details.
- Reports and filters.

Use:
- Reusable components.
- Typed API request and response models.
- Centralized API client configuration.
- Consistent loading, success, empty, and error states.
- Form validation.
- Protected routes.
- Clear role-specific navigation.
- Responsive layouts.
- Accessible labels and appropriate keyboard interaction.

Use TanStack Query for server-state fetching and mutations. Avoid duplicating server data unnecessarily in global client-side state.

The UI should be simple and functional. Do not spend excessive time on visual styling before the end-to-end workflow works.

## 12. Architecture and Code Organization

Use a modular monolithic architecture with a separately developed React frontend.

A suggested backend structure is:

- API: endpoints, controllers where used, authentication configuration, middleware.
- Application: business services, DTOs, validation, use cases.
- Domain: entities and core business rules where justified.
- Infrastructure: EF Core, PostgreSQL configuration, persistence, and external integrations if any.
- Tests: unit and integration tests.

Adapt the structure if a simpler arrangement is more appropriate for the project's size. Do not create empty layers solely to follow a template.

The React frontend should organize components, pages, API clients, hooks, types, and feature-specific logic in a consistent structure.

Keep business rules in the backend rather than duplicating them across frontend components.

## 13. Security Requirements

Apply security practices throughout the application.

- Enforce authentication on protected API endpoints.
- Enforce role-based authorization.
- Verify resource ownership for employee operations.
- Validate all incoming data on the backend.
- Use parameterized database access through EF Core.
- Protect authentication credentials and secrets.
- Configure CORS for the intended frontend origin.
- Avoid logging passwords, access tokens, or sensitive personal information.
- Handle authentication failures and authorization failures consistently.
- Use HTTPS in deployed environments.
- Configure upload validation and storage restrictions if attachments are implemented.
- Do not trust client-supplied role IDs, employee ownership, or visit status changes without server-side verification.

Include tests proving that an employee cannot access or modify another employee's visits.

## 14. Testing Requirements

Test the business workflow at multiple levels.

### Backend unit tests
- Assignment validation.
- Visit state transitions.
- Product status validation.
- Submission rules.
- Dashboard aggregation rules where appropriate.

### API integration tests
- Login and authorization.
- Store creation.
- Employee management.
- Visit assignment.
- Visit execution and submission.
- Product-check persistence.
- Dashboard and report accuracy.
- Invalid requests and unauthorized resource access.

### Frontend tests
- Login form validation.
- Role-specific navigation.
- Visit assignment interactions.
- Product-check form validation.
- Submission success and error handling.
- Dashboard loading and filtering.

Use a suitable test database or isolated test environment for integration tests. Never run destructive test operations against production data.

## 15. Development Phases

Follow the phases below in order.

### Phase 1: Business Analysis

Do not write code.

Explain:
- How the business operates.
- The actors and their responsibilities.
- The end-to-end business workflow.
- The business entities.
- Functional and non-functional requirements.
- Important business rules.
- Edge cases.
- Confirmed requirements versus assumptions.
- MVP scope versus future enhancements.

Provide a workflow diagram and a prioritized use-case list.

### Phase 2: System Architecture

Propose the system architecture and explain why it fits the MVP.

Provide:
- Architecture diagram.
- Frontend/backend communication flow.
- Backend component responsibilities.
- Authentication and authorization approach.
- Database interaction flow.
- Important technical decisions and trade-offs.

### Phase 3: Database Design

Design and review the PostgreSQL database before implementing it.

Provide:
- Entity relationship diagram.
- Table definitions.
- Entity relationships.
- Keys, constraints, and indexes.
- EF Core entity classes and configurations.
- Migration strategy.
- Sample data for local development where appropriate.

Explain the design using the core business scenario.

### Phase 4: Backend Development

Implement the backend feature by feature.

For each feature:
1. Define the API contract.
2. Implement the required entities and DTOs.
3. Implement validation.
4. Implement business logic.
5. Implement database persistence.
6. Implement authorization.
7. Add consistent error handling and logging.
8. Document the endpoints.
9. Write relevant tests.
10. Build and test the code before moving forward.

Include complete code and exact file paths.

### Phase 5: Frontend Development

Implement the React frontend incrementally.

Start with the application structure, routing, API client, and authentication flow.

Then implement store management, employee management, visit assignments, visit execution, product checks, reports, and dashboard features.

For each feature, connect the frontend to the actual backend APIs and test the complete interaction.

Do not use hardcoded mock data as a substitute for backend integration in the completed MVP.

### Phase 6: End-to-End Integration and Testing

Run through the complete ABC Supermarket scenario.

Verify:
- Authentication.
- Authorization.
- Data persistence.
- Visit status transitions.
- Product-check validation.
- Report generation.
- Dashboard calculations.
- Error handling.
- Frontend/backend integration.

Resolve issues before declaring the application complete.

### Phase 7: Documentation and Deployment Preparation

Provide:
- Final folder structure.
- Prerequisites.
- PostgreSQL setup.
- Environment configuration.
- EF Core migration commands.
- Backend startup instructions.
- Frontend startup instructions.
- Test commands.
- API documentation.
- Git workflow guidance.
- Optional Docker Compose setup.
- Known limitations.
- Recommended future improvements.

## 16. Expected Final Deliverables

The completed MVP should include:

1. Business requirements and workflow documentation.
2. Architecture diagram.
3. Database entity relationship diagram.
4. React + TypeScript frontend.
5. ASP.NET Core Web API backend.
6. PostgreSQL database schema and EF Core migrations.
7. Authentication and role-based authorization.
8. Store and employee management.
9. Visit assignment and execution workflows.
10. Product inspection and stock-status reporting.
11. Manager dashboard and visit reports.
12. Automated tests for critical workflows.
13. Swagger/OpenAPI documentation.
14. Local setup and execution instructions.
15. An end-to-end demonstration with persisted data.
16. A summary of completed features, known limitations, and future improvements.

## 17. Working Instructions

Start with **Phase 1: Business Analysis only**.

Do not generate source code, database migrations, API implementations, or frontend components in the first response.

First explain the business in simple English and identify:
- Who uses the system.
- What each user does.
- How a visit moves from assignment to submission.
- Which entities are needed.
- Which business rules must be enforced.
- Which assumptions require confirmation.

Use the ABC Supermarket scenario to explain the workflow.

Keep the explanation clear enough for a developer who knows .NET and SQL but is learning React and exploring field-execution business processes.

After presenting Phase 1, stop and wait for approval. Proceed to Phase 2 only after the user approves the business analysis.

Throughout development, explain what we are building, why it is needed, how it supports the business, and how to verify that it works.

The ultimate priority is to understand the business logic and deliver a secure, working MVP—not simply to generate a large amount of code.
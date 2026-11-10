-- Dedicated tables for administrator functions.
-- The application creates these automatically at startup when a PostgreSQL connection
-- string (ConnectionStrings:DefaultConnection, Audit:ConnectionString, or
-- Admin:ConnectionString) is configured. Run this script manually only if the host
-- cannot create them.

-- Audit trail for employee, supervisor, and administrator actions.
create table if not exists public.audit_logs (
    id bigint generated always as identity primary key,
    occurred_at timestamptz not null default now(),
    user_id uuid null,
    email text not null default '',
    account_type text not null default '',
    department text not null default '',
    category text not null default '',
    action text not null default '',
    entity_type text not null default '',
    entity_id text not null default '',
    details text not null default '',
    ip_address text not null default '',
    user_agent text not null default '',
    succeeded boolean not null default true
);

create index if not exists ix_audit_logs_occurred_at on public.audit_logs (occurred_at desc);
create index if not exists ix_audit_logs_email on public.audit_logs (email);
create index if not exists ix_audit_logs_action on public.audit_logs (action);
create index if not exists ix_audit_logs_category on public.audit_logs (category);

-- Employee accounts provisioned from the administrator workspace. Passwords are never
-- stored here; only who created the account, for which role and department, and when.
create table if not exists public.admin_created_accounts (
    id bigint generated always as identity primary key,
    created_at timestamptz not null default now(),
    email text not null,
    user_id uuid null,
    role text not null default '',
    department text not null default '',
    created_by_user_id uuid null,
    created_by_email text not null default ''
);

create index if not exists ix_admin_created_accounts_created_at on public.admin_created_accounts (created_at desc);
create index if not exists ix_admin_created_accounts_email on public.admin_created_accounts (email);

-- General user sign-ups (not admin-created). Tracks who created their account, when, and onboarding progress.
-- Sign-up sources: admin, self-service, invitation, import.
create table if not exists public.user_signups (
    id bigint generated always as identity primary key,
    created_at timestamptz not null default now(),
    user_id uuid not null,
    email text not null,
    signup_source text not null default 'self-service',
    onboarding_status text not null default 'pending',
    role text not null default 'Employee',
    department text not null default '',
    invited_by_user_id uuid null,
    notes text null default null
);

create index if not exists ix_user_signups_created_at on public.user_signups (created_at desc);
create index if not exists ix_user_signups_user_id on public.user_signups (user_id);
create index if not exists ix_user_signups_email on public.user_signups (email);
create index if not exists ix_user_signups_source on public.user_signups (signup_source);

-- Run this in the Supabase SQL Editor to enable listing, editing, and deleting
-- completed forms, and to store completed employee forms.

drop policy if exists "Users can update their own validation submissions" on public.validation_submissions;
create policy "Users can update their own validation submissions"
    on public.validation_submissions for update to authenticated
    using (auth.uid() = user_id)
    with check (auth.uid() = user_id);

drop policy if exists "Users can delete their own validation submissions" on public.validation_submissions;
create policy "Users can delete their own validation submissions"
    on public.validation_submissions for delete to authenticated
    using (auth.uid() = user_id);

create table if not exists public.employee_submissions (
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references auth.users (id) on delete cascade,
    employee_name text not null,
    department text not null,
    position text not null,
    study_date date,
    form_data jsonb not null check (jsonb_typeof(form_data) = 'object'),
    created_at timestamptz not null default now(),
    updated_at timestamptz not null default now()
);

create index if not exists ix_validation_submissions_user_created
    on public.validation_submissions (user_id, created_at desc);

create index if not exists ix_employee_submissions_user_created
    on public.employee_submissions (user_id, created_at desc);

create index if not exists ix_employee_submissions_department_created
    on public.employee_submissions (department, created_at desc);

alter table public.employee_submissions enable row level security;

drop policy if exists "Users can read their own employee submissions" on public.employee_submissions;
create policy "Users can read their own employee submissions"
    on public.employee_submissions for select to authenticated
    using (auth.uid() = user_id);

drop policy if exists "Users can add their own employee submissions" on public.employee_submissions;
create policy "Users can add their own employee submissions"
    on public.employee_submissions for insert to authenticated
    with check (auth.uid() = user_id);

drop policy if exists "Users can update their own employee submissions" on public.employee_submissions;
create policy "Users can update their own employee submissions"
    on public.employee_submissions for update to authenticated
    using (auth.uid() = user_id)
    with check (auth.uid() = user_id);

drop policy if exists "Users can delete their own employee submissions" on public.employee_submissions;
create policy "Users can delete their own employee submissions"
    on public.employee_submissions for delete to authenticated
    using (auth.uid() = user_id);

grant select, insert, update, delete on public.validation_submissions to authenticated;
grant select, insert, update, delete on public.employee_submissions to authenticated;

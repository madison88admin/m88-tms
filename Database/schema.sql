create table if not exists public.validation_submissions (
    id uuid primary key default gen_random_uuid(),
    user_id uuid not null references auth.users (id) on delete cascade,
    supervisor_name text not null,
    department text not null,
    position text not null,
    headcount numeric(12, 2) not null check (headcount >= 0.5),
    employee_count integer not null check (employee_count >= 1),
    study_date date,
    form_data jsonb not null,
    created_at timestamptz not null default now()
);

alter table public.validation_submissions enable row level security;

drop policy if exists "Users can add their own validation submissions" on public.validation_submissions;
create policy "Users can add their own validation submissions"
    on public.validation_submissions for insert to authenticated
    with check (auth.uid() = user_id);

drop policy if exists "Users can read their own validation submissions" on public.validation_submissions;
create policy "Users can read their own validation submissions"
    on public.validation_submissions for select to authenticated
    using (auth.uid() = user_id);

create table if not exists public.validation_drafts (
    user_id uuid primary key references auth.users (id) on delete cascade,
    form_data jsonb not null,
    updated_at timestamptz not null default now()
);

alter table public.validation_drafts enable row level security;

drop policy if exists "Users can read their own validation draft" on public.validation_drafts;
create policy "Users can read their own validation draft"
    on public.validation_drafts for select to authenticated
    using (auth.uid() = user_id);

drop policy if exists "Users can insert their own validation draft" on public.validation_drafts;
create policy "Users can insert their own validation draft"
    on public.validation_drafts for insert to authenticated
    with check (auth.uid() = user_id);

drop policy if exists "Users can update their own validation draft" on public.validation_drafts;
create policy "Users can update their own validation draft"
    on public.validation_drafts for update to authenticated
    using (auth.uid() = user_id)
    with check (auth.uid() = user_id);

drop policy if exists "Users can delete their own validation draft" on public.validation_drafts;
create policy "Users can delete their own validation draft"
    on public.validation_drafts for delete to authenticated
    using (auth.uid() = user_id);

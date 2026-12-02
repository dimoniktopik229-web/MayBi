-- MayBi document storage. Local JSON remains the application's primary storage.
create table public.maybi_documents (
  user_id uuid not null references auth.users(id) on delete cascade,
  document_name text not null check (document_name in ('settings', 'productivity', 'calendar')),
  payload jsonb not null check (jsonb_typeof(payload) = 'object'),
  schema_version integer not null default 1 check (schema_version > 0),
  revision bigint not null default 1 check (revision > 0),
  updated_at timestamptz not null default now(),
  primary key (user_id, document_name)
);
alter table public.maybi_documents enable row level security;
revoke all on public.maybi_documents from anon;
grant select, insert, update, delete on public.maybi_documents to authenticated;
create policy maybi_documents_owner on public.maybi_documents
  for all to authenticated
  using ((select auth.uid()) = user_id)
  with check ((select auth.uid()) = user_id);
create function public.maybi_document_revision() returns trigger
language plpgsql set search_path = '' as $$
begin
  new.revision := old.revision + 1;
  new.updated_at := now();
  return new;
end;
$$;
revoke all on function public.maybi_document_revision() from public, anon, authenticated;
create trigger maybi_document_revision before update on public.maybi_documents
  for each row execute function public.maybi_document_revision();

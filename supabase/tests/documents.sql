begin;
select set_config('maybi.test_user', gen_random_uuid()::text, true);
insert into auth.users (id) values (current_setting('maybi.test_user')::uuid);
select set_config('request.jwt.claim.sub', current_setting('maybi.test_user'), true);
set local role authenticated;
insert into public.maybi_documents (user_id, document_name, payload)
values (auth.uid(), 'settings', '{"synthetic":true}'::jsonb);
do $$ begin
  if (select count(*) from public.maybi_documents) <> 1 then raise exception 'Owner read failed'; end if;
end $$;
update public.maybi_documents set payload = '{"synthetic":true,"updated":true}'::jsonb;
do $$ begin
  if not exists (select 1 from public.maybi_documents where revision = 2 and payload->>'updated' = 'true')
  then raise exception 'Update/revision failed'; end if;
end $$;
select set_config('request.jwt.claim.sub', gen_random_uuid()::text, true);
do $$ begin
  if exists (select 1 from public.maybi_documents) then raise exception 'Other user can read data'; end if;
  update public.maybi_documents set payload = '{}'::jsonb;
  if found then raise exception 'Other user can update data'; end if;
  delete from public.maybi_documents;
  if found then raise exception 'Other user can delete data'; end if;
  begin
    insert into public.maybi_documents (user_id, document_name, payload)
    values (current_setting('maybi.test_user')::uuid, 'productivity', '{}'::jsonb);
    raise exception 'Other user can insert data';
  exception when insufficient_privilege then null;
  end;
end $$;
select set_config('request.jwt.claim.sub', current_setting('maybi.test_user'), true);
delete from public.maybi_documents;
do $$ begin
  if exists (select 1 from public.maybi_documents) then raise exception 'Owner delete failed'; end if;
end $$;
reset role;
select 'PASS: owner CRUD, revision, cross-user isolation; synthetic data rolled back' as result;
rollback;

-- 037_asset_base_fitted.sql: whether a miniature's modelled base was guessed from its mesh. The web app guesses at upload (mesh/fit.ts);
-- miniatures uploaded before that carry whatever base the upload form held, so each is refit once by BaseBackfill and marked.
alter table management.asset add column base_fitted boolean not null default true;
update management.asset set base_fitted = false where kind = 'miniature';

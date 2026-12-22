// viewer/src/lib/api/client.ts
// One function per management endpoint the browser plays through (client/src/Core/ManagementClient.cs). Every request
// sends the protocol version header and a fresh bearer; a problem+json answer becomes a ManagementError.

import { ManagementError } from '../live/management';
import { PROTOCOL_VERSION } from '../protocol/wire.generated';
import type { TableState, TerrainVolume } from '../protocol/wire.generated';
import type {
  ArmySummary, AssetDto, CreateGameRequest, GameImportResult, GameInfo, GrantableEffectDto, LayoutSummary, Page, PropertiesSummary, RandomTable, RandomTableRequest, RuleTextDto,
} from './types';

export interface Api {
  createGame(request: CreateGameRequest): Promise<GameInfo>;
  joinGame(id: string): Promise<GameInfo>;
  leaveGame(id: string): Promise<void>;
  endGame(id: string): Promise<void>;
  deleteGame(id: string): Promise<void>;
  listProperties(): Promise<PropertiesSummary[]>;
  /** Every page of /v1/armies?limit=200. */
  /** The account's armies; `gameRules` names the game whose compatibility each army's `disabledReason` gives. */
  listArmies(gameRules?: string): Promise<ArmySummary[]>;
  /** GET /v1/builtin; null on 404 (nothing published: the packed catalog applies). */
  builtinCatalog(): Promise<unknown | null>;
  /** Every page of /v1/assets?kind=terrain&limit=200, uploaded assets only. */
  terrainAssets(): Promise<AssetDto[]>;
  /** GET /v1/assets/{id}/volumes. */
  assetVolumes(id: string): Promise<TerrainVolume[]>;
  listLayouts(): Promise<LayoutSummary[]>;
  getLayout(id: string): Promise<TableState>;
  saveLayout(table: TableState): Promise<TableState>;
  deleteLayout(id: string): Promise<void>;
  /** GET /v1/layouts/builtin: the predefined tables. */
  builtinLayouts(): Promise<TableState[]>;
  /** GET /v1/properties/{hash}/rules: the pinned set's rule texts. */
  ruleTexts(hash: string): Promise<RuleTextDto[]>;
  /** GET /v1/properties/{hash}/grants: the pinned set's grantable effects. */
  grantableEffects(hash: string): Promise<GrantableEffectDto[]>;
  /** POST /v1/layouts/random. */
  randomTable(request: RandomTableRequest): Promise<RandomTable>;
  /** GET /v1/games/{id}/export (admin): the game as a file, named as the server names it. */
  exportGame(id: string): Promise<{ fileName: string; text: string }>;
  /** POST /v1/games/import (admin): a file from exportGame, sent as it is, becomes a replay on this server. */
  importGame(text: string): Promise<GameImportResult>;
}

const defaultBase = (): string => import.meta.env.VITE_API_BASE ?? '';

/** The filename of a Content-Disposition header (`attachment; filename="x"`, or RFC 5987's `filename*=UTF-8''x`); null without one. */
export function fileNameOf(header: string | null): string | null {
  if (header === null) return null;
  const star = /filename\*\s*=\s*(?:UTF-8'')?([^;]+)/i.exec(header);
  if (star !== null) return decodeURIComponent(star[1]!.trim().replace(/^"|"$/g, ''));
  const plain = /filename\s*=\s*("?)([^";]+)\1/i.exec(header);
  return plain === null ? null : plain[2]!.trim();
}

export function apiOf(jwt: () => Promise<string>, base: string = defaultBase(), fetchFn: typeof fetch = fetch): Api {
  /** `body` is serialised to JSON; a string `raw` is sent as it is (a file that is already JSON). */
  async function send(method: string, path: string, body?: unknown, raw?: string): Promise<Response> {
    const headers: Record<string, string> = {
      authorization: `Bearer ${await jwt()}`,
      'Tabletop-Client-Version': String(PROTOCOL_VERSION),
    };
    if (body !== undefined || raw !== undefined) headers['content-type'] = 'application/json';
    const response = await fetchFn(`${base}${path}`, { method, headers, body: raw ?? (body === undefined ? undefined : JSON.stringify(body)) });
    if (!response.ok) {
      const problem = (await response.json().catch(() => ({}))) as { title?: string; detail?: string };
      throw new ManagementError(problem.detail ?? problem.title ?? `${path} answered ${response.status}`, response.status);
    }
    return response;
  }
  const maybe = async <T>(path: string): Promise<T | null> => {
    try { return await read<T>('GET', path); } catch (e) { if (e instanceof ManagementError && e.status === 404) return null; throw e; }
  };
  const read = async <T>(method: string, path: string, body?: unknown): Promise<T> => (await send(method, path, body)).json() as Promise<T>;
  const none = async (method: string, path: string): Promise<void> => { await send(method, path); };

  return {
    createGame: (request) => read('POST', '/v1/games', request),
    joinGame: (id) => read('POST', `/v1/games/${id}/join`),
    leaveGame: (id) => none('POST', `/v1/games/${id}/leave`),
    endGame: (id) => none('POST', `/v1/games/${id}/end`),
    deleteGame: (id) => none('DELETE', `/v1/games/${id}`),
    async exportGame(id) {
      const response = await send('GET', `/v1/games/${id}/export`);
      return { fileName: fileNameOf(response.headers.get('content-disposition')) ?? `game-${id}.tabletop.json`, text: await response.text() };
    },
    importGame: async (text) => (await send('POST', '/v1/games/import', undefined, text)).json() as Promise<GameImportResult>,
    listProperties: () => read('GET', '/v1/properties'),
    ruleTexts: (hash) => read('GET', `/v1/properties/${hash}/rules`),
    grantableEffects: (hash) => read('GET', `/v1/properties/${hash}/grants`),
    builtinCatalog: () => maybe('/v1/builtin'),
    async terrainAssets() {
      const assets: AssetDto[] = [];
      let after: string | null = null;
      do {
        const page: Page<AssetDto> = await read('GET', `/v1/assets?kind=terrain&limit=200${after === null ? '' : `&after=${after}`}`);
        assets.push(...page.items.filter((a) => a.uploaded));
        after = page.next ?? null;
      } while (after !== null);
      return assets;
    },
    assetVolumes: (id) => read('GET', `/v1/assets/${id}/volumes`),
    listLayouts: () => read('GET', '/v1/layouts'),
    getLayout: (id) => read('GET', `/v1/layouts/${id}`),
    saveLayout: (table) => read('POST', '/v1/layouts', table),
    deleteLayout: (id) => none('DELETE', `/v1/layouts/${id}`),
    builtinLayouts: () => read('GET', '/v1/layouts/builtin'),
    randomTable: (request) => read('POST', '/v1/layouts/random', request),
    async listArmies(gameRules) {
      const armies: ArmySummary[] = [];
      let after: string | null = null;
      do {
        const page: Page<ArmySummary> = await read('GET', `/v1/armies?limit=200${after === null ? '' : `&after=${after}`}${gameRules === undefined ? '' : `&gameRules=${encodeURIComponent(gameRules)}`}`);
        armies.push(...page.items);
        after = page.next ?? null;
      } while (after !== null);
      return armies;
    },
  };
}

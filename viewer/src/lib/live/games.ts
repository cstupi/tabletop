// viewer/src/lib/live/games.ts
// The source picker's game list: GET /v1/games with the session JWT (admin watch spec → The viewer).
// An admin watches any game it lists; a non-admin is refused at connect unless it plays in it.

import { ManagementError } from './management';
import type { GameStatus } from '../protocol/wire.generated';

/** management's `GameSummary` (server/management/Games/GameDtos.cs), as the browser receives it. */
export type GameSummary = {
  readonly id: string;
  readonly name: string;
  readonly status: GameStatus;
  readonly createdBy: string;
  readonly createdAt: string;
  readonly participants: number;
  readonly participantNames: readonly string[];
  /** The signed-in account is a participant. */
  readonly joined: boolean;
  /** The name of the game's rule set; absent from a server that does not send it. */
  readonly ruleSet?: string;
  /** The rule set's id, game system, edition and display name ("Grimdark Future 3.6"); absent from a server that does not send them. */
  readonly gameRules?: string;
  readonly gameSystem?: string;
  readonly edition?: string;
  readonly displayName?: string;
  /** The game's teams, and those with a participant holding an army. */
  readonly teams?: number;
  readonly teamsReady?: number;
  /** Where a game in play stands, as the game server last wrote it; absent before (lobby, setup). */
  readonly progress?: GameProgress | null;
  /** When it ended; absent while not ended. */
  readonly endedAt?: string | null;
};

/** management's `GameProgress` (libs/Tabletop.Protocol/GameProgress.cs): the round, the acting team's ordinal, the accounts an open Ask
 *  waits on, and once ended the winners' ordinals (one wins, several draw, none is no result). */
export type GameProgress = {
  readonly round: number;
  readonly actingTeam?: number | null;
  readonly waitingOn: readonly string[];
  readonly outcome?: readonly number[] | null;
};

/** Management leaves `next` out of the last page. */
type Page = { readonly items: readonly GameSummary[]; readonly next?: string | null };

/** One row of the list as the picker shows it. */
export type GameRow = { readonly id: string; readonly name: string; readonly status: string; readonly players: string; readonly created: string };

const defaultBase = (): string => import.meta.env.VITE_API_BASE ?? '';

/** Every page of the keyset, newest game first. */
export async function listGames(
  sessionJwt: string, options: { readonly joined?: boolean } = {}, base: string = defaultBase(), fetchFn: typeof fetch = fetch,
): Promise<GameSummary[]> {
  const games: GameSummary[] = [];
  let after: string | null = null;
  do {
    const path: string = `/v1/games?limit=200${options.joined === true ? '&joined=true' : ''}${after === null ? '' : `&after=${after}`}`;
    const response = await fetchFn(`${base}${path}`, { headers: { authorization: `Bearer ${sessionJwt}` } });
    if (!response.ok) {
      const problem = (await response.json().catch(() => ({}))) as { title?: string; detail?: string };
      throw new ManagementError(problem.detail ?? problem.title ?? `${path} answered ${response.status}`, response.status);
    }
    const page = (await response.json()) as Page;
    games.push(...page.items);
    after = page.next ?? null;
  } while (after !== null);
  return games;
}

/** Created time in UTC, to the minute. */
export function rowOf(game: GameSummary): GameRow {
  return {
    id: game.id, name: game.name, status: game.status,
    players: game.participantNames.length === 0 ? 'nobody' : game.participantNames.join(', '),
    created: game.createdAt.slice(0, 16).replace('T', ' '),
  };
}

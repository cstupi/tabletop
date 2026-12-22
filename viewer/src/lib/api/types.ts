// viewer/src/lib/api/types.ts
// Management's DTOs, typed by hand from client/src/Core/ManagementDtos.cs and the server records (they are not generated).

import type { DeploymentZone, Enforcement, GameInfo, GameStatus, RuleSetFacts, SchedulerShape, TableSize, TerrainPlacement, ZoneLegs } from '../protocol/wire.generated';

export type { Enforcement, GameInfo, GameStatus, RuleSetFacts, SchedulerShape };

/** POST /v1/games/import's answer: the new replay's game id, and what the import changed to fit this server. */
export interface GameImportResult {
  readonly id: string;
  readonly warnings: readonly string[];
}

export interface CreateGameRequest {
  readonly name: string;
  readonly propertiesHash: string;
  readonly schedulerShape: SchedulerShape;
  readonly enforcement: Enforcement;
  readonly waitsBetweenSteps: false;
}
/** A row of GET /v1/properties: the current set of one catalog rule set. */
export interface PropertiesSummary {
  readonly contentHash: string; readonly name: string; readonly gameRules: string; readonly default: boolean;
  readonly ruleSetFacts?: RuleSetFacts | null;
}
export interface ArmySummary {
  readonly id: string; readonly name: string; readonly gameSystem: string; readonly source: string;
  readonly units: number; readonly models: number; readonly edition: string; readonly displayName: string;
  /** Why it cannot be played in the game whose rule set `listArmies(gameRules)` named; null or absent when it can. */
  readonly disabledReason?: string | null;
}
export interface Page<T> { readonly items: readonly T[]; readonly next?: string | null }

export interface LayoutSummary { readonly id: string; readonly name: string; readonly size: TableSize; readonly terrain: number; readonly markers: number }
export interface AssetDto {
  readonly id: string; readonly name: string; readonly kind: 'model' | 'terrain' | 'texture'; readonly hash: string;
  readonly byteSize: number; readonly contentType: string; readonly uploaded: boolean; readonly scale: number;
}
export type Planet = 'generic' | 'hospitable' | 'wasteland' | 'death' | 'ruins';
export interface RandomTableRequest {
  readonly size: TableSize; readonly planet: Planet; readonly zones?: readonly DeploymentZone[]; readonly seed?: number;
  /** The game's Side Battle legs (Welcome's `zones`); absent is ZoneLegs.Default. */
  readonly legs?: ZoneLegs;
}
export interface RandomTable {
  readonly seed: number; readonly terrain: readonly TerrainPlacement[]; readonly unplaced: readonly string[]; readonly unlisted: readonly string[];
}

/** GET /v1/properties/{hash}/rules: a pinned set's rule catalog row (ManagementDtos.RuleTextDto); `played` absent reads true. */
export interface RuleTextDto {
  readonly name: string; readonly kind: string; readonly takesParameter: boolean; readonly ruleText: string; readonly played?: boolean;
}
/** GET /v1/properties/{hash}/grants (ManagementDtos.GrantableEffectDto). */
export interface GrantableEffectDto { readonly entryName: string; readonly effectId: string; readonly duration: string }

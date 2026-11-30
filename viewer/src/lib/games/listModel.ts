// viewer/src/lib/games/listModel.ts
// The create dialog's defaults and the rule-set pickers' labels. The page's sections are homeView.ts.

import type { CreateGameRequest, PropertiesSummary } from '../api/types';

/** HomeScreen's Create: the defaults the dialog opens with (the default rule set, else the first, alternating activation, Enforcement 'warn'). */
export function createDefaults(packs: readonly PropertiesSummary[]): CreateGameRequest | null {
  const first = packs.find((p) => p.default) ?? packs[0];
  if (first === undefined) return null;
  return { name: '', propertiesHash: first.contentHash, schedulerShape: 'alternating-activation', enforcement: 'warn', waitsBetweenSteps: false };
}

/** CreateDefaults.PackLabel: a set's rule set's display name ("Grimdark Future 3.6"), else the set's name. */
export const packLabel = (p: PropertiesSummary): string => p.ruleSetFacts?.displayName ?? p.name;

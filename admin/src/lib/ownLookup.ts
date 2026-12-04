/**
 * Prototype-safe lookup in a table keyed by wire values.
 */

/**
 * Reads the value a table holds for a key of its own, never one inherited from the prototype (`constructor`, `toString`).
 *
 * @param table - The table.
 * @param key - A key that may come from the wire.
 * @returns The value, or undefined when the table has no entry of its own for the key.
 */
export const ownValue = <T>(table: Readonly<Record<string, T>>, key: string): T | undefined =>
  Object.hasOwn(table, key) ? table[key] : undefined

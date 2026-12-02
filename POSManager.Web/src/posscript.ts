// Helpers for the PosScript editor: syntax highlighting, snippets and the sample project.

export type SegmentKind = 'plain' | 'command' | 'key' | 'string' | 'number' | 'comment'

export interface Segment {
  text: string
  kind: SegmentKind
}

const COMMANDS = new Set(['category', 'product', 'stock', 'price', 'quick', 'deactivate'])
const KEYS = new Set(['barcode', 'plu', 'cost', 'price', 'stock', 'category', 'quick', 'note', 'in', 'out', 'set', 'on', 'off'])
const NUMBER = /^\d+(\.\d+)?$/

/** Splits one line of PosScript into coloured pieces. Mirrors the tokenizer used by the API. */
export function highlightLine(line: string): Segment[] {
  const segments: Segment[] = []
  let i = 0
  let firstWord = true

  while (i < line.length) {
    const c = line[i]

    if (/\s/.test(c)) {
      let end = i
      while (end < line.length && /\s/.test(line[end])) end++
      segments.push({ text: line.slice(i, end), kind: 'plain' })
      i = end
      continue
    }

    if (c === '#' || (c === '/' && line[i + 1] === '/')) {
      segments.push({ text: line.slice(i), kind: 'comment' })
      break
    }

    if (c === '"') {
      let end = i + 1
      while (end < line.length) {
        if (line[end] === '\\' && end + 1 < line.length) {
          end += 2
          continue
        }
        if (line[end] === '"') {
          end++
          break
        }
        end++
      }
      segments.push({ text: line.slice(i, end), kind: 'string' })
      i = end
      firstWord = false
      continue
    }

    let end = i
    while (end < line.length && !/\s/.test(line[end]) && line[end] !== '"') end++
    const word = line.slice(i, end)
    const lower = word.toLowerCase()

    let kind: SegmentKind = 'plain'
    if (firstWord && COMMANDS.has(lower)) kind = 'command'
    else if (!firstWord && KEYS.has(lower)) kind = 'key'
    else if (NUMBER.test(word)) kind = 'number'

    segments.push({ text: word, kind })
    firstWord = false
    i = end
  }

  return segments
}

export const SAMPLE_SCRIPT = `# Weekend restock. Lines starting with # are comments.
category "Drinks" "Cold and hot drinks"
category "Groceries"

product "Cola 50cl" barcode 5449000000996 cost 220 price 300 stock 24 category "Drinks" quick
product "Sugar 1kg" cost 800 price 1000 stock 10 category "Groceries"

stock "Cola 50cl" in 12 note "Delivery from depot"
price "Sugar 1kg" 1100
`

export const SNIPPETS: { label: string; text: string }[] = [
  { label: 'Category', text: 'category "Name" "Optional description"' },
  { label: 'Product', text: 'product "Name" barcode 0000000000000 cost 0 price 0 stock 0 category "General"' },
  { label: 'Stock in', text: 'stock "Product name" in 10 note "Delivery"' },
  { label: 'Stock count', text: 'stock "Product name" set 25' },
  { label: 'Price', text: 'price "Product name" 500 cost 400' },
  { label: 'Quick access', text: 'quick "Product name" on' },
]

export const REFERENCE: { syntax: string; description: string }[] = [
  { syntax: 'category "Name" ["Description"]', description: 'Creates a category (skipped if it exists).' },
  {
    syntax: 'product "Name" price 300 [cost 200] [stock 10] [barcode …] [plu …] [category "…"] [quick]',
    description: 'Creates a product. Only the price is required. Stops if the name, barcode or PLU already exists.',
  },
  { syntax: 'stock "Product" in|out <n> [note "…"]', description: 'Adds or removes stock and records a movement.' },
  { syntax: 'stock "Product" set <n>', description: 'Sets the stock to an exact count.' },
  { syntax: 'price "Product" <amount> [cost <amount>]', description: 'Changes the selling (and optionally cost) price.' },
  { syntax: 'quick "Product" on|off', description: 'Adds or removes the product from Quick Access.' },
  { syntax: 'deactivate "Product"', description: 'Hides the product from sales. History is kept.' },
]

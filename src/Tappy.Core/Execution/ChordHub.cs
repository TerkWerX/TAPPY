namespace Tappy.Core.Execution;

// A shared rendezvous only. Never call another engine or output adapter while holding this lock.
public sealed class ChordHub
{
    internal enum Outcome { Pending, Solo, Suppressed, Fire, Cancelled }

    internal sealed class Ticket(GestureRule rule, bool primary, long timestamp, bool rehearsal)
    {
        internal readonly GestureRule Rule = rule;
        internal readonly bool Primary = primary;
        internal readonly long Timestamp = timestamp;
        internal readonly bool Rehearsal = rehearsal;
        internal Ticket? Partner;
        internal bool Released;
        internal bool Cancelled;
        internal bool Expired;
    }

    private readonly object _gate = new();
    private readonly HashSet<Ticket> _tickets = [];

    internal Ticket Join(GestureRule rule, bool primary, long now, long frequency, bool rehearsal)
    {
        lock (_gate)
        {
            var ticket = new Ticket(rule, primary, now, rehearsal);
            foreach (var other in _tickets)
            {
                if (other.Cancelled || other.Expired || other.Released || other.Rehearsal != rehearsal ||
                    other.Rule.Device != rule.Device || other.Rule.Source != rule.Source || other.Rule.Bank != rule.Bank)
                { continue; }
                if (other.Partner is not null)
                {
                    // A repeated stroke before the group finishes makes the match ambiguous.
                    other.Cancelled = other.Partner.Cancelled = ticket.Cancelled = true;
                    break;
                }
                if (primary == other.Primary || Math.Abs((decimal)now - other.Timestamp) * 1000 >= 60m * frequency)
                { continue; }
                other.Partner = ticket;
                ticket.Partner = other;
                break;
            }
            _tickets.Add(ticket);
            return ticket;
        }
    }

    internal Outcome Check(Ticket ticket, bool release, bool expired)
    {
        lock (_gate)
        {
            ticket.Released |= release;
            ticket.Expired |= expired && ticket.Partner is null;
            var outcome = ticket.Cancelled ? Outcome.Cancelled :
                ticket.Partner is { } other
                    ? !ticket.Released ? Outcome.Pending :
                        !ticket.Primary ? Outcome.Suppressed :
                        other.Released ? Outcome.Fire : Outcome.Pending
                    : ticket.Released || ticket.Expired ? Outcome.Solo : Outcome.Pending;
            if (outcome != Outcome.Pending) { _tickets.Remove(ticket); }
            return outcome;
        }
    }

    internal void Cancel(string device)
    {
        lock (_gate)
        {
            foreach (var ticket in _tickets.Where(t => t.Rule.Device == device || t.Rule.PartnerDevice == device).ToArray())
            {
                ticket.Cancelled = true;
                if (ticket.Partner is { } partner) { partner.Cancelled = true; }
                _tickets.Remove(ticket);
            }
        }
    }

    internal void Abandon(Ticket ticket)
    {
        lock (_gate)
        {
            ticket.Cancelled = true;
            if (ticket.Partner is { } other) { other.Cancelled = true; }
            _tickets.Remove(ticket);
        }
    }
}

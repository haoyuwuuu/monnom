using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Antlr4.Runtime;

namespace Nom.Parser
{
    public class ReturnStmt : AStmt
    {
        public readonly IExpr Expr;
        public ReturnStmt(IExpr e, ISourceSpan locs):base(locs)
        {
            this.Expr = e;
        }
        public override IEnumerable<Identifier> UsedIdentifiers
        {
            get
            {
                // a bare `return;` has no expression
                return Expr == null ? Enumerable.Empty<Identifier>() : Expr.FreeVars;
            }
        }

        public override void PrettyPrint(PrettyPrinter p)
        {
            p.Write("return", Start);
            if (Expr != null)
            {
                p.WriteWhitespace();
                Expr.PrettyPrint(p);
            }
            p.WritePunctuation(";");
            p.WriteWhitespace();
        }

        public override Ret Visit<Arg, Ret>(IStmtVisitor<Arg, Ret> visitor, Arg arg = default(Arg))
        {
            return visitor.VisitReturnStmt(this, arg);
        }
    }

    public partial interface IStmtVisitor<in S, out R>
    {
        Func<ReturnStmt, S, R> VisitReturnStmt { get; }
    }
}

using System;
using System.Collections.Generic;
using System.Text;

namespace Nom.Parser
{
    public class RefIdentExpr : AExpr, IAccessorExpr, IAnnotatedAstNode<Language.IParameterizedSpecRef<Language.IParameterizedSpec>>
    {
        public RefIdentExpr(IExpr accessor, RefIdentifier identifier) : base(accessor.Start.SpanTo(identifier.End))
        {
            Accessor = accessor;
            Identifier = identifier;
        }
        public IExpr Accessor { get; }
        public RefIdentifier Identifier { get; }
        /// <summary>
        /// The method or class that the identifier refers to with its type arguments, null if that is not known
        /// </summary>
        public Language.IParameterizedSpecRef<Language.IParameterizedSpec> Annotation { get; set; }
        public override IEnumerable<Identifier> FreeVars => Accessor.FreeVars;

        public override void PrettyPrint(PrettyPrinter p)
        {
            if(Accessor!=null)
            {
                Accessor.PrettyPrint(p);
                p.WritePunctuation(".");
            }
            Identifier.PrettyPrint(p);
        }

        public override R Visit<S, R>(IExprVisitor<S, R> visitor, S state)
        {
            return visitor.VisitRefIdentExpr(this, state);
        }
    }

    public partial interface IExprVisitor<in S, out R>
    {
        Func<RefIdentExpr, S, R> VisitRefIdentExpr { get; }
    }
}

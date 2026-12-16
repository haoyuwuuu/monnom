using Microsoft.VisualBasic;
using System;
using System.Collections.Generic;
using System.Text;
using Nom.Parser;
using Nom.Language;
using Nom.Language.SpecExtensions;
using System.Linq;
using System.Reflection.Metadata;
using System.Security.Cryptography.X509Certificates;
using System.Diagnostics;
using Nom.TypeChecker;
using System.Data;
using System.IO;
using System.Runtime.InteropServices.ComTypes;

namespace Nom.BenchmarkGenerator
{
    class FullDevolution
    {
        private static ulong FreshVarCounter = 0;
        private static string GetFreshVarID()
        {
            return "__bm_fresh_" + (FreshVarCounter++).ToString();
        }
        private static bool IsThis(IExpr expr)
        {
            return expr is IdentExpr ie && ie.Accessor == null && (ie.Name.Name == "this" || ie.Name.Name == "dis");
        }
        //The name under which the visitors below handle `this.field`. No variable can have it
        private static string ThisField(string field)
        {
            return "this." + field;
        }
        //ThisField(field) if e is `this.field`, otherwise null
        private static string AsThisField(RefIdentExpr e)
        {
            return IsThis(e.Accessor) && (e.Accessor as IdentExpr).Name.Name == "this" && !e.Identifier.Arguments.Any() ? ThisField(e.Identifier.Name.Name) : null;
        }
        //Whether value can be substituted for a constructor parameter or field in the code that uses gives the
        //reads of. It has to mean the same there as at the construction site, so it must be a plain name that
        //- is not `this`/`dis`: in a record literal's field initializers they mean the new record
        //- the code does not declare around a place where it reads the parameter or field
        //- still has the same value when the code reads it: a lambda or a record method reads a mutable
        //  field of the object around it at every call
        private static bool IsSubstitutable(string name, IExpr value, NameUses uses)
        {
            return value is IdentExpr ie && ie.Accessor == null && !IsThis(value)
                && new string[] { name, ThisField(name) }.All(read =>
                    !(uses.DeclaredAround.TryGetValue(read, out var declared) && declared.Contains(ie.Name.Name))
                    && (ie.Annotation?.HasFixedValue == true || !uses.ReadInClosure.Contains(read)));
        }
        public static FullDevolution Instance { get; } = new FullDevolution();
        private FullDevolution() { }
        internal enum ClassDevolutionKind { NominalTyped, NominalUntyped, Struct, StructTyped, StructUntyped, Lambda, LambdaTyped, LambdaUntyped, StructDictionary };
        internal enum InterfaceDevolutionKind { Typed, Untyped, Removed };

        internal interface IFullDevolutionVersion
        {
            bool IsRelevantForInheritance { get; }
            bool IsUntyped { get; }
            bool IsPresent { get; }
            IInterfaceSpec InterfaceObject { get; }
            Ret Visit<Arg, Ret>(IFullDevolutionVersionVisitor<Arg, Ret> visitor, Arg arg = default(Arg));
            void ProcessReplacements();
            void Reset();
        }
        internal interface IFullDevolutionVersionVisitor<in Arg, out Ret>
        {
            Func<ClassDevolutionVersion, Arg, Ret> VisitClassDevolutionVersion { get; }
            Func<InterfaceDevolutionVersion, Arg, Ret> VisitInterfaceDevolutionVersion { get; }
        }
        internal class ClassDevolutionVersion : IFullDevolutionVersion
        {
            public ClassDevolutionVersion(IClassSpec cls, ClassDevolutionKind kind)
            {
                ClassObject = cls;
                Kind = kind;
            }
            public IClassSpec ClassObject { get; }
            public IInterfaceSpec InterfaceObject => ClassObject;
            public ClassDevolutionKind Kind { get; }

            public bool IsRelevantForInheritance => Kind == ClassDevolutionKind.NominalTyped || Kind == ClassDevolutionKind.NominalUntyped;

            public bool IsUntyped => Kind == ClassDevolutionKind.NominalUntyped || Kind == ClassDevolutionKind.LambdaUntyped || Kind == ClassDevolutionKind.StructUntyped || Kind == ClassDevolutionKind.StructDictionary || Kind == ClassDevolutionKind.Lambda || Kind == ClassDevolutionKind.Struct;

            public bool IsPresent => Kind == ClassDevolutionKind.NominalTyped || Kind == ClassDevolutionKind.NominalUntyped;

            public Ret Visit<Arg, Ret>(IFullDevolutionVersionVisitor<Arg, Ret> visitor, Arg arg = default)
            {
                return visitor.VisitClassDevolutionVersion(this, arg);
            }

            private List<ReplacementExpr> replacements = new List<ReplacementExpr>();
            private List<MethodDecl> methodDecls = new List<MethodDecl>();
            private List<MethodDef> methodDefs = new List<MethodDef>();
            private List<FieldDecl> fields = new List<FieldDecl>();
            private List<Constructor> constructors = new List<Constructor>();
            public void RegisterReplacement(ReplacementExpr e)
            {
                replacements.Add(e);
            }
            public void RegisterMethodDecl(MethodDecl md)
            {
                methodDecls.Add(md);
            }
            public void RegisterMethodDef(MethodDef md)
            {
                methodDefs.Add(md);
            }
            public void RegisterConstructor(Constructor cd)
            {
                constructors.Add(cd);
            }
            public void RegisterField(FieldDecl fd)
            {
                fields.Add(fd);
            }
            public override string ToString()
            {
                switch (Kind)
                {
                    case ClassDevolutionKind.NominalTyped:
                        return "C";
                    case ClassDevolutionKind.NominalUntyped:
                        return "D";
                    case ClassDevolutionKind.StructTyped:
                    case ClassDevolutionKind.Struct:
                        return "S";
                    case ClassDevolutionKind.StructUntyped:
                        return "T";
                    case ClassDevolutionKind.LambdaTyped:
                    case ClassDevolutionKind.Lambda:
                        return "L";
                    case ClassDevolutionKind.LambdaUntyped:
                        return "M";
                    case ClassDevolutionKind.StructDictionary:
                        return "U";
                    default:
                        return "X";
                }
            }

            //Evaluates the arguments of e and the assignments of the constructor at the construction site, once
            //and in order. Afterwards fieldValues has for every assigned field an expression to put into the
            //replacement in its place. A value that cannot be put there directly is bound to a fresh letvar, which
            //is added to letBindings and has to enclose the replacement. uses has the reads of the code that the
            //field values are put into; the reads of the constructor are added to it.
            //
            //`this` in the constructor is the new object. For a lambda, only `this.field` is possible
            //(ObjectUseVisitor), which is replaced like the plain name of the field. For a record, an assignment
            //that uses `this` cannot be evaluated before the record exists: its expression becomes the
            //initializer of the field, in which `this` is the new record, and so do those of all assignments
            //after it. The result has the names of these fields, in the order in which they are assigned
            private static List<string> EvaluateConstructor(NewExpr e, Constructor constructor, IFullDevolutionData data, IFullDevolutionData newData, FullDevolutionVisitor visitor, NameUses uses, bool forLambda, IDictionary<string, IExpr> fieldValues, Stack<(Identifier, IExpr)> letBindings)
            {
                var assignments = constructor.PreSuperStatements.Cast<AssignStmt>().Select(stmt => (stmt.Variable.Name, stmt.Expression.Visit(visitor, newData))).ToList();
                foreach (var assignment in assignments)
                {
                    assignment.Item2.Visit(NameUsesVisitor.Instance, (uses, new HashSet<string>(), false));
                }
                IExpr Bind(string name, IExpr value)
                {
                    if (IsSubstitutable(name, value, uses) || (forLambda && value is ALiteralExpr))
                    {
                        return value;
                    }
                    Identifier freshIdent = new Identifier(name + GetFreshVarID());
                    letBindings.Push((freshIdent, value));
                    return new IdentExpr(freshIdent) { Annotation = new IdentExprAnnotation(freshIdent.Name, true) };
                }
                Dictionary<string, IExpr> values = new Dictionary<string, IExpr>();
                foreach (var pair in e.Args.Zip(constructor.Args, (argexp, argdec) => (argexp, argdec)))
                {
                    values.Add(pair.argdec.Name.Name, Bind(pair.argdec.Name.Name, pair.argexp.Visit(visitor, data)));
                }
                List<string> lateFields = new List<string>();
                //how the initializers can read the fields that have no value before the record exists
                Dictionary<string, IExpr> lateReads = new Dictionary<string, IExpr>();
                foreach (var assignment in assignments)
                {
                    var ident = new Identifier(assignment.Name);
                    if (!forLambda && IsThis(assignment.Item2))
                    {
                        fieldValues[assignment.Name] = assignment.Item2;
                        lateReads[assignment.Name] = assignment.Item2;
                        continue;
                    }
                    //an initializer reads them before the rest of its expression, because `this` can have
                    //another meaning in the place where the expression uses them
                    Stack<(Identifier, IExpr)> readBindings = new Stack<(Identifier, IExpr)>();
                    Dictionary<string, IExpr> localValues = new Dictionary<string, IExpr>(values);
                    NameUses reads = NameUsesVisitor.UsesOf(assignment.Item2);
                    foreach (var lateRead in lateReads.Where(lr => reads.Reads(lr.Key) && !values.ContainsKey(lr.Key)))
                    {
                        Identifier readIdent = new Identifier(lateRead.Key + GetFreshVarID());
                        readBindings.Push((readIdent, lateRead.Value));
                        localValues[lateRead.Key] = new IdentExpr(readIdent);
                    }
                    var expr = EncloseInLetBindings(assignment.Item2.Visit(SubstitutionVisitor.Instance, (localValues, SubstitutionsFor(e, data))), readBindings, e.Locs);
                    if (!forLambda && (lateFields.Count > 0 || NameUsesVisitor.UsesOf(expr).UsesThis))
                    {
                        fieldValues[assignment.Name] = expr;
                        lateFields.Add(assignment.Name);
                        lateReads[assignment.Name] = new RefIdentExpr(new IdentExpr(new Identifier("this")), new RefIdentifier(ident, new List<Parser.IType>()));
                        continue;
                    }
                    var value = Bind(assignment.Name, expr);
                    fieldValues[assignment.Name] = value;
                    //a parameter hides the field of the same name in the rest of the constructor
                    values.TryAdd(assignment.Name, value);
                    if (forLambda)
                    {
                        values[ThisField(assignment.Name)] = value;
                    }
                }
                return lateFields;
            }

            private static IExpr EncloseInLetBindings(IExpr expr, Stack<(Identifier, IExpr)> letBindings, ISourceSpan locs)
            {
                while (letBindings.Count > 0)
                {
                    var top = letBindings.Pop();
                    expr = new LetVarExpr(top.Item1, top.Item2, expr, locs);
                }
                return expr;
            }

            //The type arguments that the replacement of e puts in place of the type parameters of the class
            private static ITypeEnvironment<ITypeArgument> SubstitutionsFor(NewExpr e, IFullDevolutionData data)
            {
                return FullDevolutionVisitor.TypeConversionVisitor.Instance.ConvertArguments(e.Annotation.Substitutions, data);
            }

            private IExpr GenerateLambdaReplacement(NewExpr e, IFullDevolutionData data, FullDevolutionVisitor visitor)
            {
                var method = methodDefs.Single();

                if (constructors.Count == 0 && fields.All(fd => fd.InitExpr != null))
                {
                    constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), method.Locs), new List<IExpr>(), new Block(new List<IStmt>(), method.Locs), method.Locs));
                }

                if (constructors.Count != 1)
                {
                    throw new Exception("Invalid constructor configuration for lambdaification");
                }
                var constructor = constructors.Single();
                Dictionary<string, IExpr> fieldValues = new Dictionary<string, IExpr>();
                foreach (FieldDecl fd in fields)
                {
                    if (fd.InitExpr != null)
                    {
                        fieldValues[fd.Ident.Name] = fd.InitExpr.Visit(visitor, data);
                    }
                }
                var newData = data.CreateInContainerData(this.InterfaceObject);
                method = visitor.VisitMethodDef(method, newData);
                var uses = new NameUses();
                NameUsesVisitor.Instance.VisitMethodDef(method, (uses, new HashSet<string>(), false));
                Stack<(Identifier, IExpr)> letBindings = new Stack<(Identifier, IExpr)>();
                EvaluateConstructor(e, constructor, data, newData, visitor, uses, true, fieldValues, letBindings);
                var reads = fieldValues.Concat(fieldValues.Select(fv => new KeyValuePair<string, IExpr>(ThisField(fv.Key), fv.Value))).ToDictionary(fv => fv.Key, fv => fv.Value);
                method = SubstitutionVisitor.Instance.VisitMethodDef(method, (reads, SubstitutionsFor(e, data)));
                var lambda = new LambdaExpr(method.ArgDefs, method.Code, method.Returns, e.Start);
                return EncloseInLetBindings(lambda, letBindings, e.Locs);
            }

            internal IExpr GenerateTypedReplacement(NewExpr e, IFullDevolutionData data)
            {
                switch (Kind)
                {
                    case ClassDevolutionKind.NominalTyped:
                    case ClassDevolutionKind.NominalUntyped:
                        return e;
                    case ClassDevolutionKind.LambdaTyped:
                    case ClassDevolutionKind.Lambda:
                        return GenerateLambdaReplacement(e, data, FullDevolutionVisitor.Instance);
                    case ClassDevolutionKind.StructTyped:
                    case ClassDevolutionKind.Struct:
                        {
                            List<StructFieldDecl> sfds = new List<StructFieldDecl>();
                            Dictionary<string, Parser.IExpr> initExprs = new Dictionary<string, IExpr>();
                            foreach (FieldDecl fd in fields)
                            {
                                if (fd.InitExpr != null)
                                {
                                    initExprs[fd.Ident.Name] = fd.InitExpr.Visit(FullDevolutionVisitor.Instance, data);
                                }
                            }
                            if (constructors.Count > 1 || (constructors.Count == 0 && initExprs.Count != fields.Count))
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            if (constructors.Count == 0)
                            {
                                constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), e.Locs), new List<IExpr>(), new Block(new List<IStmt>(), e.Locs), e.Locs));
                            }
                            if (constructors.Count != 1)
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            var constructor = constructors.Single();

                            var rinits = new Dictionary<string, IExpr>(initExprs);
                            var substitutions = SubstitutionsFor(e, data);
                            Stack<(Identifier, IExpr)> letBindings = new Stack<(Identifier, IExpr)>();
                            var newData = data.CreateInContainerData(InterfaceObject);
                            var lateFields = EvaluateConstructor(e, constructor, data, newData, FullDevolutionVisitor.Instance, new NameUses(), false, rinits, letBindings);
                            IExpr retExpr = new StructExpr(
                                fields.OrderBy(fd => lateFields.IndexOf(fd.Ident.Name))
                                .Select(fd => FullDevolutionVisitor.Instance.VisitFieldDecl(fd, newData))
                                .Select(fd => new StructFieldDecl(((ISubstitutable<Language.IType>)fd.Type.Annotation).Substitute(substitutions).ToParserType(fd.Type.Locs), fd.Ident, rinits[fd.Ident.Name])),
                                methodDefs
                                .Select(md => FullDevolutionVisitor.Instance.VisitMethodDef(md, newData))
                                .Select(md => SubstitutionVisitor.Instance.VisitMethodDef(md, (new Dictionary<string, IExpr>(), substitutions))),
                                new List<StructAssignment>(),
                                e.Locs);
                            return EncloseInLetBindings(retExpr, letBindings, e.Locs);
                        }
                    case ClassDevolutionKind.LambdaUntyped:
                    case ClassDevolutionKind.StructUntyped:
                    case ClassDevolutionKind.StructDictionary:
                        return GenerateUntypedReplacement(e, data);
                    default:
                        throw new Exception();
                }
            }
            internal IExpr GenerateUntypedReplacement(NewExpr e, IFullDevolutionData data)
            {
                switch (Kind)
                {
                    case ClassDevolutionKind.NominalTyped:
                    case ClassDevolutionKind.NominalUntyped:
                        return e;
                    case ClassDevolutionKind.LambdaUntyped:
                    case ClassDevolutionKind.Lambda:
                        return GenerateLambdaReplacement(e, data, FullDevolutionVisitorUntyped.Instance);
                    case ClassDevolutionKind.StructUntyped:
                    case ClassDevolutionKind.StructDictionary:
                    case ClassDevolutionKind.Struct:
                        {
                            List<StructFieldDecl> sfds = new List<StructFieldDecl>();
                            Dictionary<string, Parser.IExpr> initExprs = new Dictionary<string, IExpr>();
                            foreach (FieldDecl fd in fields)
                            {
                                if (fd.InitExpr != null)
                                {
                                    initExprs[fd.Ident.Name] = fd.InitExpr.Visit(FullDevolutionVisitorUntyped.Instance, data);
                                }
                            }
                            if (constructors.Count > 1 || (constructors.Count == 0 && initExprs.Count != fields.Count))
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            if (constructors.Count == 0)
                            {
                                constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), e.Locs), new List<IExpr>(), new Block(new List<IStmt>(), e.Locs), e.Locs));
                            }
                            if (constructors.Count != 1)
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            var constructor = constructors.Single();

                            var rinits = new Dictionary<string, IExpr>(initExprs);
                            var substitutions = SubstitutionsFor(e, data);
                            Stack<(Identifier, IExpr)> letBindings = new Stack<(Identifier, IExpr)>();
                            var newData = data.CreateInContainerData(InterfaceObject);
                            var lateFields = EvaluateConstructor(e, constructor, data, newData, FullDevolutionVisitorUntyped.Instance, new NameUses(), false, rinits, letBindings);
                            IExpr retExpr = new StructExpr(
                                fields.OrderBy(fd => lateFields.IndexOf(fd.Ident.Name))
                                .Select(fd => FullDevolutionVisitorUntyped.Instance.VisitFieldDecl(fd, newData))
                                .Select(fd => new StructFieldDecl(((ISubstitutable<Language.IType>)fd.Type.Annotation).Substitute(substitutions).ToParserType(fd.Type.Locs), fd.Ident, rinits[fd.Ident.Name])),
                                methodDefs
                                .Select(md => FullDevolutionVisitorUntyped.Instance.VisitMethodDef(md, newData))
                                .Select(md => SubstitutionVisitor.Instance.VisitMethodDef(md, (new Dictionary<string, IExpr>(), substitutions))),
                                new List<StructAssignment>(),
                                e.Locs);
                            return EncloseInLetBindings(retExpr, letBindings, e.Locs);
                        }
                    case ClassDevolutionKind.LambdaTyped:
                    case ClassDevolutionKind.StructTyped:
                        return GenerateTypedReplacement(e, data);
                    default:
                        throw new Exception();
                }
            }

            public void ProcessReplacements()
            {
                switch (Kind)
                {
                    case ClassDevolutionKind.NominalTyped:
                        break;
                    case ClassDevolutionKind.NominalUntyped:
                        break;
                    case ClassDevolutionKind.StructTyped:
                    case ClassDevolutionKind.StructUntyped:
                        {
                            if (replacements.Count == 0)
                            {
                                break;
                            }
                            List<StructFieldDecl> sfds = new List<StructFieldDecl>();
                            Dictionary<string, Parser.IExpr> initExprs = new Dictionary<string, IExpr>();
                            foreach (FieldDecl fd in fields)
                            {
                                if (fd.InitExpr != null)
                                {
                                    initExprs[fd.Ident.Name] = fd.InitExpr;
                                }
                            }
                            if (constructors.Count > 1 || (constructors.Count == 0 && initExprs.Count != fields.Count))
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            if (constructors.Count == 0)
                            {
                                constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), replacements[0].Locs), new List<IExpr>(), new Block(new List<IStmt>(), replacements[0].Locs), replacements[0].Locs));
                            }
                            if (constructors.Count != 1)
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            var constructor = constructors.Single();
                            Queue<ReplacementExpr> rqueue = new Queue<ReplacementExpr>(replacements);
                            List<ReplacementExpr> newReplacements = new List<ReplacementExpr>();
                            while (rqueue.Count > 0)
                            {
                                var re = rqueue.Dequeue();
                                var rinits = new Dictionary<string, IExpr>(initExprs);
                                var substitutions = (re.OriginalExpr as NewExpr).Annotation.Substitutions;
                                var argpairs = (re.OriginalExpr as NewExpr).Args.Zip(constructor.Args, (argexp, argdec) => (argexp, argdec)).ToList();
                                Dictionary<string, IExpr> argsubsts = new Dictionary<string, IExpr>();
                                Stack<(Identifier, IExpr)> letBindings = new Stack<(Identifier, IExpr)>();
                                foreach (var pair in argpairs)
                                {
                                    if (IsSubstitutable(pair.argdec.Name.Name, pair.argexp, new NameUses()))
                                    {
                                        argsubsts.Add(pair.argdec.Name.Name, pair.argexp);
                                    }
                                    else
                                    {
                                        Identifier freshIdent = new Identifier(pair.argdec.Name.Name + GetFreshVarID());
                                        argsubsts.Add(pair.argdec.Name.Name, new IdentExpr(freshIdent));
                                        letBindings.Push((freshIdent, pair.argexp));
                                    }
                                }
                                //var argsubsts = argpairs.ToDictionary(p => p.Item2.Name.Name, p => p.Item1);
                                foreach (AssignStmt stmt in constructor.PreSuperStatements)
                                {
                                    if (stmt.Expression is IdentExpr)
                                    {
                                        var substExp = stmt.Expression.Visit(SubstitutionVisitor.Instance, (argsubsts, substitutions));
                                        argsubsts.Add(stmt.Variable.Name, substExp);
                                        rinits[stmt.Variable.Name] = substExp;
                                    }
                                    else
                                    {
                                        Identifier freshIdent = new Identifier(stmt.Variable.Name + GetFreshVarID());
                                        letBindings.Push((freshIdent, stmt.Expression.Visit(SubstitutionVisitor.Instance, (argsubsts, substitutions))));
                                        argsubsts.Add(stmt.Variable.Name, new IdentExpr(freshIdent));
                                        rinits[stmt.Variable.Name] = new IdentExpr(freshIdent);
                                    }
                                }
                                try
                                {
                                    re.Expr = new StructExpr(fields.Select(fd => new StructFieldDecl(((ISubstitutable<Language.IType>)fd.Type.Annotation).Substitute(substitutions).ToParserType(fd.Type.Locs), fd.Ident, rinits[fd.Ident.Name])), methodDefs.Select(md => SubstitutionVisitor.Instance.VisitMethodDef(md, (new Dictionary<string, IExpr>(), substitutions))), new List<StructAssignment>(), re.Locs);
                                    while (letBindings.Count > 0)
                                    {
                                        var top = letBindings.Pop();
                                        re.Expr = new LetVarExpr(top.Item1, top.Item2, re.Expr, re.Locs);
                                    }
                                }
                                catch (UnreplacedReplacementExprException)
                                {
                                    newReplacements.Add(re);
                                }
                            }
                            if (newReplacements.Count > 0)
                            {
                                replacements = newReplacements;
                                throw new UnreplacedReplacementExprException();
                            }
                        }
                        break;
                    case ClassDevolutionKind.StructDictionary:
                        {
                            if (replacements.Count == 0)
                            {
                                break;
                            }
                            List<StructFieldDecl> sfds = new List<StructFieldDecl>();
                            Dictionary<string, Parser.IExpr> initExprs = new Dictionary<string, IExpr>();
                            foreach (FieldDecl fd in fields)
                            {
                                if (fd.InitExpr != null)
                                {
                                    initExprs[fd.Ident.Name] = fd.InitExpr;
                                }
                            }
                            if (constructors.Count > 1 || (constructors.Count == 0 && initExprs.Count != fields.Count))
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            if (constructors.Count == 0)
                            {
                                constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), replacements[0].Locs), new List<IExpr>(), new Block(new List<IStmt>(), replacements[0].Locs), replacements[0].Locs));
                            }
                            if (constructors.Count != 1)
                            {
                                throw new Exception("Invalid constructor configuration for structification");
                            }
                            var constructor = constructors.Single();
                            Queue<ReplacementExpr> rqueue = new Queue<ReplacementExpr>(replacements);
                            List<ReplacementExpr> newReplacements = new List<ReplacementExpr>();
                            while (rqueue.Count > 0)
                            {
                                var re = rqueue.Dequeue();
                                var rinits = new Dictionary<string, IExpr>(initExprs);
                                var substitutions = (re.OriginalExpr as NewExpr).Annotation.Substitutions;
                                var argpairs = (re.OriginalExpr as NewExpr).Args.Zip(constructor.Args, (argexp, argdec) => (argexp, argdec)).ToList();
                                Dictionary<string, IExpr> argsubsts = new Dictionary<string, IExpr>();
                                Stack<(Identifier, IExpr)> letBindings = new Stack<(Identifier, IExpr)>();
                                foreach (var pair in argpairs)
                                {
                                    if (IsSubstitutable(pair.argdec.Name.Name, pair.argexp, new NameUses()))
                                    {
                                        argsubsts.Add(pair.argdec.Name.Name, pair.argexp);
                                    }
                                    else
                                    {
                                        Identifier freshIdent = new Identifier(pair.argdec.Name.Name + GetFreshVarID());
                                        argsubsts.Add(pair.argdec.Name.Name, new IdentExpr(freshIdent));
                                        letBindings.Push((freshIdent, pair.argexp));
                                    }
                                }
                                //var argsubsts = argpairs.ToDictionary(p => p.Item2.Name.Name, p => p.Item1);
                                foreach (AssignStmt stmt in constructor.PreSuperStatements)
                                {
                                    if (stmt.Expression is IdentExpr)
                                    {
                                        var substExp = stmt.Expression.Visit(SubstitutionVisitor.Instance, (argsubsts, substitutions));
                                        argsubsts.Add(stmt.Variable.Name, substExp);
                                        rinits[stmt.Variable.Name] = substExp;
                                    }
                                    else
                                    {
                                        Identifier freshIdent = new Identifier(stmt.Variable.Name + GetFreshVarID());
                                        letBindings.Push((freshIdent, stmt.Expression.Visit(SubstitutionVisitor.Instance, (argsubsts, substitutions))));
                                        argsubsts.Add(stmt.Variable.Name, new IdentExpr(freshIdent));
                                        rinits[stmt.Variable.Name] = new IdentExpr(freshIdent);
                                    }
                                }
                                var structAssignments = new List<StructAssignment>();
                                foreach (FieldDecl fd in fields)
                                {
                                    structAssignments.Add(new StructAssignment(fd.Ident, rinits[fd.Ident.Name]));
                                    //fields.Select(fd => new StructFieldDecl(((ISubstitutable<Language.IType>)fd.Type.Annotation).Substitute(substitutions).ToParserType(fd.Type.Locs), fd.Ident, rinits[fd.Ident.Name]))
                                }
                                foreach (MethodDef md in methodDefs)
                                {
                                    MethodDef mds = SubstitutionVisitor.Instance.VisitMethodDef(md, (argsubsts, substitutions));
                                    structAssignments.Add(new StructAssignment(mds.Name.Name, new LambdaExpr(mds.ArgDefs, mds.Code, mds.Returns, mds.Start)));
                                }
                                try
                                {
                                    re.Expr = new StructExpr(new List<StructFieldDecl>(), new List<MethodDef>(), structAssignments, re.Locs);
                                    while (letBindings.Count > 0)
                                    {
                                        var top = letBindings.Pop();
                                        re.Expr = new LetVarExpr(top.Item1, top.Item2, re.Expr, re.Locs);
                                    }
                                }
                                catch (UnreplacedReplacementExprException)
                                {
                                    newReplacements.Add(re);
                                }
                            }
                            if (newReplacements.Count > 0)
                            {
                                replacements = newReplacements;
                                throw new UnreplacedReplacementExprException();
                            }
                        }
                        break;
                    case ClassDevolutionKind.LambdaTyped:
                    case ClassDevolutionKind.LambdaUntyped:
                        {

                            var method = methodDefs.Single();

                            if (constructors.Count == 0 && fields.All(fd => fd.InitExpr != null))
                            {
                                constructors.Add(new Constructor(VisibilityNode.Public, new List<VarDecl>(), new Block(new List<IStmt>(), method.Locs), new List<IExpr>(), new Block(new List<IStmt>(), method.Locs), method.Locs));
                            }

                            if (constructors.Count != 1)
                            {
                                throw new Exception("Invalid constructor configuration for lambdaification");
                            }
                            var constructor = constructors.Single();
                            Dictionary<string, Parser.IExpr> initExprs = new Dictionary<string, IExpr>();
                            foreach (FieldDecl fd in fields)
                            {
                                if (fd.InitExpr != null)
                                {
                                    initExprs[fd.Ident.Name] = fd.InitExpr;
                                }
                            }
                            //foreach (AssignStmt stmt in constructor.PreSuperStatements)
                            //{
                            //    var argpairs = (re.OriginalExpr as NewExpr).Args.Zip(constructor.Args, (argexp, argdec) => (argexp, argdec)).ToList();
                            //    initExprs[stmt.Variable.Name] = stmt.Expression;
                            //}

                            foreach (ReplacementExpr re in replacements)
                            {
                                var rinits = new Dictionary<string, IExpr>(initExprs);
                                var argpairs = (re.OriginalExpr as NewExpr).Args.Zip(constructor.Args, (argexp, argdec) => (argexp, argdec)).ToList();
                                var substitutions = (re.OriginalExpr as NewExpr).Annotation.Substitutions;
                                foreach (AssignStmt stmt in constructor.PreSuperStatements)
                                {
                                    rinits[stmt.Variable.Name] = stmt.Expression.Visit(SubstitutionVisitor.Instance, (argpairs.ToDictionary(p => p.Item2.Name.Name, p => p.Item1), substitutions));
                                }
                                re.Expr = new LambdaExpr(method.ArgDefs, SubstitutionVisitor.Instance.VisitBlock(method.Code, (rinits, substitutions)).AsBlock(), method.Returns, re.Start);
                            }
                        }
                        break;
                    case ClassDevolutionKind.Lambda:
                        throw new Exception();
                }
            }

            public void Reset()
            {
                this.methodDecls.Clear();
                this.methodDefs.Clear();
                this.fields.Clear();
                this.constructors.Clear();
                this.replacements.Clear();
            }
        }

        internal class UnreplacedReplacementExprException : Exception
        {

        }

        //Visits code with the state that Declare gives for the names that are declared around it: parameters,
        //local variables, in a record literal `this` and `dis`, and in its methods the fields of the record
        private abstract class ScopedVisitor<S> : ConversionVisitor<S>
        {
            //the state for the scope of the given names, inside the scope that s is for
            protected abstract S Declare(S s, IEnumerable<string> names);

            public override Func<LambdaExpr, S, IExpr> VisitLambdaExpr => (e, s) => base.VisitLambdaExpr(e, Declare(s, e.Arguments.Select(arg => arg.Name.Name)));

            public override Func<MethodDef, S, MethodDef> VisitMethodDef => (md, s) => base.VisitMethodDef(md, Declare(s, md.Args.Select(arg => arg.Name.Name)));

            public override Func<StructExpr, S, IExpr> VisitStructExpr => (e, s) =>
            {
                bool different = false;
                s = Declare(s, new string[] { "this", "dis" });
                var fields = VisitList(e.Fields, s, VisitStructFieldDecl, ref different);
                var methods = VisitList(e.Methods, Declare(s, e.Fields.Select(fd => fd.Ident.Name)), VisitMethodDef, ref different);
                var assignments = VisitList(e.StructAssignments, s, (sa, s) =>
                {
                    var expr = sa.Expression.Visit(this, s);
                    return expr == sa.Expression ? sa : new StructAssignment(sa.Variable, expr);
                }, ref different);
                return different ? new StructExpr(fields, methods, assignments, e.Locs) : e;
            };

            public override Func<Block, S, IStmt> VisitBlock => (block, s) =>
            {
                bool different = false;
                List<IStmt> stmts = new List<IStmt>();
                foreach (var stmt in block)
                {
                    var nstmt = stmt.Visit(this, s);
                    different = different || nstmt != stmt;
                    stmts.Add(nstmt);
                    if (stmt is DeclStmt decl)
                    {
                        s = Declare(s, new string[] { decl.Var.Name });
                    }
                }
                return different ? new Block(stmts, block.Locs) : block;
            };

            public override Func<ForeachStmt, S, IStmt> VisitForeachStmt => (stmt, s) =>
            {
                var vd = VisitVarDecl(stmt.Var, s);
                var range = stmt.Range.Visit(this, s);
                var block = stmt.Block.Visit(this, Declare(s, new string[] { stmt.Var.Name.Name })).AsBlock();
                return vd != stmt.Var || range != stmt.Range || block != stmt.Block ? new ForeachStmt(vd, range, block, stmt.Locs) : stmt;
            };

            public override Func<LetExpr, S, IExpr> VisitLetExpr => (e, s) =>
            {
                var type = e.Declaration.Type.Visit(this, s);
                var bindExpr = e.Declaration.InitExpr.Visit(this, s);
                var body = e.Body.Visit(this, Declare(s, new string[] { e.Declaration.Ident.Name }));
                return type != e.Declaration.Type || bindExpr != e.Declaration.InitExpr || body != e.Body ? new LetExpr(new StructFieldDecl(type, e.Declaration.Ident, bindExpr), body, e.Locs) : e;
            };

            public override Func<LetVarExpr, S, IExpr> VisitLetVarExpr => (e, s) =>
            {
                var bindExpr = e.BindExpr.Visit(this, s);
                var body = e.Body.Visit(this, Declare(s, new string[] { e.Ident.Name }));
                return bindExpr != e.BindExpr || body != e.Body ? new LetVarExpr(e.Ident, bindExpr, body, e.Locs) : e;
            };
        }

        private class SubstitutionVisitor : ScopedVisitor<(IDictionary<string, IExpr>, ITypeEnvironment<Language.ITypeArgument>)>
        {
            private SubstitutionVisitor() { }
            public static SubstitutionVisitor Instance { get; } = new SubstitutionVisitor();

            //a declared name hides the name to substitute, and a declared `this` hides `this.field`
            protected override (IDictionary<string, IExpr>, ITypeEnvironment<Language.ITypeArgument>) Declare((IDictionary<string, IExpr>, ITypeEnvironment<Language.ITypeArgument>) s, IEnumerable<string> names)
            {
                bool IsHidden(string name) => names.Contains(name.Split('.')[0]);
                return s.Item1.Keys.Any(IsHidden) ? (s.Item1.Where(kv => !IsHidden(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value), s.Item2) : s;
            }

            public override Func<RefIdentExpr, (IDictionary<string, IExpr>, ITypeEnvironment<Language.ITypeArgument>), IExpr> VisitRefIdentExpr => (e, s) =>
            {
                string thisField = AsThisField(e);
                return thisField != null && s.Item1.ContainsKey(thisField) ? s.Item1[thisField] : base.VisitRefIdentExpr(e, s);
            };

            public override Func<IdentExpr, (IDictionary<string, IExpr>, ITypeEnvironment<Language.ITypeArgument>), IExpr> VisitIdentExpr => (e, s) =>
            {
                if (e.Accessor == null && s.Item1.ContainsKey(e.Name.Name))
                {
                    return s.Item1[e.Name.Name];
                }
                return e;
            };

            public override Func<Parser.ClassType, (IDictionary<string, IExpr>, ITypeEnvironment<ITypeArgument>), Parser.IType> VisitClassType => (ct, s) =>
            {
                return ((ISubstitutable<Language.IType>)ct.Annotation)?.Substitute(s.Item2).ToParserType(ct.Locs);
            };

            public override Func<MethodDef, (IDictionary<string, IExpr>, ITypeEnvironment<ITypeArgument>), MethodDef> VisitMethodDef => (md, s) =>
            {
                var ret = base.VisitMethodDef(md, s);
                if (ret.Annotation == null && md.Annotation != null)
                {
                    ret.Annotation = md.Annotation.Substitute(s.Item2);
                }
                return ret;
            };

            public override Func<FieldDecl, (IDictionary<string, IExpr>, ITypeEnvironment<ITypeArgument>), FieldDecl> VisitFieldDecl => (fd, s) =>
            {
                return base.VisitFieldDecl(fd, s);
            };
        }

        //For every name that a piece of code reads from outside: which names the code itself declares around
        //one of the places where it reads it, and whether it reads it inside a lambda or a method. Reads of
        //`this.field` have the name ThisField(field), other uses of `this` and `dis` the names "this" and "dis".
        //Assigned has the variables and fields from outside that the code assigns by their plain name
        private class NameUses
        {
            public Dictionary<string, HashSet<string>> DeclaredAround { get; } = new Dictionary<string, HashSet<string>>();
            public HashSet<string> ReadInClosure { get; } = new HashSet<string>();
            public HashSet<string> Assigned { get; } = new HashSet<string>();

            public bool Reads(string name) => DeclaredAround.ContainsKey(name);
            public bool UsesThis => DeclaredAround.Keys.Any(name => name == "dis" || name.Split('.')[0] == "this");

            public void AddRead(string name, IEnumerable<string> declaredAround, bool inClosure)
            {
                DeclaredAround.TryAdd(name, new HashSet<string>());
                DeclaredAround[name].UnionWith(declaredAround);
                if (inClosure)
                {
                    ReadInClosure.Add(name);
                }
            }
        }

        //Adds the names that the visited code reads to a NameUses. The other two parts of the state are the
        //names declared around the visited code and whether it is inside a lambda or a method
        private class NameUsesVisitor : ScopedVisitor<(NameUses, ISet<string>, bool)>
        {
            private NameUsesVisitor() { }
            public static NameUsesVisitor Instance { get; } = new NameUsesVisitor();

            public static NameUses UsesOf(IExpr expr)
            {
                var uses = new NameUses();
                expr.Visit(Instance, (uses, new HashSet<string>(), false));
                return uses;
            }

            protected override (NameUses, ISet<string>, bool) Declare((NameUses, ISet<string>, bool) s, IEnumerable<string> names)
            {
                return (s.Item1, s.Item2.Union(names).ToHashSet(), s.Item3);
            }

            public override Func<IdentExpr, (NameUses, ISet<string>, bool), IExpr> VisitIdentExpr => (e, s) =>
            {
                if (e.Accessor == null && !s.Item2.Contains(e.Name.Name))
                {
                    s.Item1.AddRead(e.Name.Name, s.Item2, s.Item3);
                }
                return e;
            };

            public override Func<RefIdentExpr, (NameUses, ISet<string>, bool), IExpr> VisitRefIdentExpr => (e, s) =>
            {
                string thisField = AsThisField(e);
                if (thisField == null)
                {
                    return base.VisitRefIdentExpr(e, s);
                }
                if (!s.Item2.Contains("this"))
                {
                    s.Item1.AddRead(thisField, s.Item2, s.Item3);
                }
                return e;
            };

            public override Func<AssignStmt, (NameUses, ISet<string>, bool), IStmt> VisitAssignStmt => (stmt, s) =>
            {
                if (!stmt.Accessor.HasElem && !s.Item2.Contains(stmt.Variable.Name))
                {
                    s.Item1.Assigned.Add(stmt.Variable.Name);
                }
                return base.VisitAssignStmt(stmt, s);
            };

            public override Func<LambdaExpr, (NameUses, ISet<string>, bool), IExpr> VisitLambdaExpr => (e, s) => base.VisitLambdaExpr(e, (s.Item1, s.Item2, true));

            public override Func<MethodDef, (NameUses, ISet<string>, bool), MethodDef> VisitMethodDef => (md, s) => base.VisitMethodDef(md, (s.Item1, s.Item2, true));
        }

        //Collects the classes whose methods or constructors use their object other than by reading a field: they
        //pass `this` on, call a method of it or assign a field. A lambda has no object of its own, so such a
        //class cannot become one
        private class ObjectUseVisitor : ConversionVisitor<ISet<IClassSpec>>
        {
            private ObjectUseVisitor() { }
            private static ObjectUseVisitor Instance { get; } = new ObjectUseVisitor();

            public static ISet<IClassSpec> ClassesThatUseTheirObject(Parser.Program program)
            {
                var classes = new HashSet<IClassSpec>();
                Instance.VisitProgram(program, classes);
                return classes;
            }

            public override Func<ClassDef, ISet<IClassSpec>, ClassDef> VisitClassDef => (cd, classes) =>
            {
                var uses = new NameUses();
                foreach (var md in cd.ImplementedMethods)
                {
                    NameUsesVisitor.Instance.VisitMethodDef(md, (uses, new HashSet<string>(), false));
                }
                foreach (var stmt in cd.Constructors.SelectMany(c => c.PreSuperStatements.Concat(c.PastSuperStatements)).OfType<AssignStmt>())
                {
                    stmt.Expression.Visit(NameUsesVisitor.Instance, (uses, new HashSet<string>(), false));
                }
                var fields = cd.Fields.Select(fd => fd.Ident.Name).ToHashSet();
                var fieldReads = fields.Select(ThisField).ToHashSet();
                if (uses.DeclaredAround.Keys.Any(name => (name == "dis" || name.Split('.')[0] == "this") && !fieldReads.Contains(name)) || uses.Assigned.Overlaps(fields))
                {
                    classes.Add(cd.Annotation as IClassSpec);
                }
                return base.VisitClassDef(cd, classes);
            };
        }

        //Collects the types that the program uses as arguments for type parameters with a bound, with that bound and
        //the class, interface or method that has the type parameter
        private class BoundedArgumentVisitor : ConversionVisitor<List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>>
        {
            private BoundedArgumentVisitor() { }
            private static BoundedArgumentVisitor Instance { get; } = new BoundedArgumentVisitor();

            public static ILookup<IInterfaceSpec, (INamedType, Language.IType, IParameterizedSpec)> CollectFrom(Parser.Program program)
            {
                var uses = new List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>();
                Instance.VisitProgram(program, uses);
                return uses.ToLookup(use => use.Argument.Element);
            }

            private static void Collect(IParameterizedSpecRef<IParameterizedSpec> reference, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)> uses)
            {
                if (reference == null)
                {
                    return;
                }
                var arguments = reference.Substitutions;
                foreach (var argument in arguments)
                {
                    var bound = argument.Key.UpperBound;
                    //a type parameter as the argument stands for its own bound
                    var type = argument.Value.AsType;
                    while (type is TypeVariable tv)
                    {
                        type = tv.ParameterSpec.UpperBound;
                    }
                    if (bound is TopType || !(type is INamedType nt))
                    {
                        continue;
                    }
                    bound = ((ISubstitutable<Language.IType>)bound).Substitute(arguments);
                    //the bound itself is always possible, because the same type takes the place of both
                    if (!bound.IsEquivalent(nt))
                    {
                        uses.Add((nt, bound, argument.Key.Parent));
                    }
                }
            }

            public override Func<Parser.ClassType, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>, Parser.IType> VisitClassType => (ct, uses) =>
            {
                Collect(ct.Annotation as INamedType, uses);
                return base.VisitClassType(ct, uses);
            };
            public override Func<InheritanceDecl, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>, InheritanceDecl> VisitInheritanceDecl => (ihd, uses) =>
            {
                Collect(ihd.Annotation, uses);
                return base.VisitInheritanceDecl(ihd, uses);
            };
            public override Func<NewExpr, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>, IExpr> VisitNewExpr => (e, uses) =>
            {
                Collect(e.Annotation, uses);
                return base.VisitNewExpr(e, uses);
            };
            public override Func<RefIdentExpr, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>, IExpr> VisitRefIdentExpr => (e, uses) =>
            {
                Collect(e.Annotation, uses);
                return base.VisitRefIdentExpr(e, uses);
            };
            public override Func<RefIdentRootExpr, List<(INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)>, IExpr> VisitRefIdentRootExpr => (e, uses) =>
            {
                Collect(e.Annotation, uses);
                return base.VisitRefIdentRootExpr(e, uses);
            };
        }

        private class CollectionVisitor : ConversionVisitor<IFullDevolutionData>
        {
            private CollectionVisitor() { }
            public static CollectionVisitor Instance { get; } = new CollectionVisitor();

            public override Func<ClassDef, IFullDevolutionData, ClassDef> VisitClassDef => (cdef, data) =>
            {
                return base.VisitClassDef(cdef, data.CreateInContainerData(cdef.Annotation));
            };

            public override Func<InterfaceDef, IFullDevolutionData, InterfaceDef> VisitInterfaceDef => (idef, data) =>
            {
                return base.VisitInterfaceDef(idef, data.CreateInContainerData(idef.Annotation));
            };

            public override Func<MethodDecl, IFullDevolutionData, MethodDecl> VisitMethodDecl => (md, data) =>
            {
                data.RegisterMethodDecl(md);
                return base.VisitMethodDecl(md, data);
            };
            public override Func<MethodDef, IFullDevolutionData, MethodDef> VisitMethodDef => (md, data) =>
            {
                data.RegisterMethodDef(md);
                return base.VisitMethodDef(md, data);
            };
            //the methods of a record literal belong to the record, not to the class whose code creates it
            public override Func<StructExpr, IFullDevolutionData, IExpr> VisitStructExpr => (e, data) => e;
            public override Func<FieldDecl, IFullDevolutionData, FieldDecl> VisitFieldDecl => (fd, data) =>
            {
                data.RegisterField(fd);
                return base.VisitFieldDecl(fd, data);
            };
            public override Func<Constructor, IFullDevolutionData, Constructor> VisitConstructorDef => (cd, data) =>
            {
                data.RegisterConstructor(cd);
                return base.VisitConstructorDef(cd, data);
            };
        }

        internal class InterfaceDevolutionVersion : IFullDevolutionVersion
        {
            public InterfaceDevolutionVersion(IInterfaceSpec ifc, InterfaceDevolutionKind kind)
            {
                InterfaceObject = ifc;
                Kind = kind;
            }
            public IInterfaceSpec InterfaceObject { get; }
            public InterfaceDevolutionKind Kind { get; }

            public bool IsRelevantForInheritance => Kind != InterfaceDevolutionKind.Removed;

            public bool IsUntyped => Kind == InterfaceDevolutionKind.Untyped;

            public bool IsPresent => Kind != InterfaceDevolutionKind.Removed;

            public Ret Visit<Arg, Ret>(IFullDevolutionVersionVisitor<Arg, Ret> visitor, Arg arg = default)
            {
                return visitor.VisitInterfaceDevolutionVersion(this, arg);
            }

            public override string ToString()
            {
                switch (Kind)
                {
                    case InterfaceDevolutionKind.Typed:
                        return "I";
                    case InterfaceDevolutionKind.Untyped:
                        return "J";
                    case InterfaceDevolutionKind.Removed:
                        return "K";
                    default:
                        return "x";
                }
            }

            public void ProcessReplacements()
            {
            }

            public void Reset()
            {
            }
        }

        private interface IValidityCheckData
        {
            IValidityCheckData GetInInheritanceDeclVersion();
            void FoundDynamicType();
            void FoundClassType(Parser.ClassType ct);
            bool IsValid { get; }
        }

        private class ValidityCheckData : IValidityCheckData
        {
            private IFullDevolutionData data;
            public ValidityCheckData(IFullDevolutionData data) { this.data = data; }
            public bool IsValid { get; set; } = true;

            public void FoundClassType(Parser.ClassType ct)
            {
                //ignore
            }

            public void FoundDynamicType()
            {
                //ignore
            }

            public IValidityCheckData GetInInheritanceDeclVersion()
            {
                return new ValidityCheckDataInInheritanceDecl(this);
            }

            private class ValidityCheckDataInInheritanceDecl : IValidityCheckData
            {
                public readonly ValidityCheckData parent;
                public ValidityCheckDataInInheritanceDecl(ValidityCheckData parent)
                {
                    this.parent = parent;
                }

                public bool IsValid => ((IValidityCheckData)parent).IsValid;

                public void FoundClassType(Parser.ClassType ct)
                {
                    var tv = new Language.TypeVisitor<object, IInterfaceSpec>();
                    tv.DefaultAction = (t, o) => null;
                    tv.NamedTypeAction = (t, o) => t.Element;
                    var key = ct.Annotation?.Visit(tv);
                    if (key != null && parent.data.Versions.ContainsKey(key))
                    {
                        if (!parent.data.Versions[key].IsPresent)
                        {
                            parent.IsValid = false;
                        }
                    }
                }

                public void FoundDynamicType()
                {
                    parent.IsValid = false;
                }

                public IValidityCheckData GetInInheritanceDeclVersion()
                {
                    return this;
                }
            }
        }

        private class CheckValidityVisitor : ConversionVisitor<IValidityCheckData>
        {
            private CheckValidityVisitor() { }
            public static CheckValidityVisitor Instance { get; } = new CheckValidityVisitor();

            public override Func<InheritanceDecl, IValidityCheckData, InheritanceDecl> VisitInheritanceDecl => (ihd, data) =>
            {
                return base.VisitInheritanceDecl(ihd, data.GetInInheritanceDeclVersion());
            };
            public override Func<Parser.DynamicType, IValidityCheckData, Parser.IType> VisitDynamicType => (dt, data) =>
           {
               data.FoundDynamicType();
               return dt;
           };
            public override Func<Parser.ClassType, IValidityCheckData, Parser.IType> VisitClassType => (t, data) =>
            {
                data.FoundClassType(t);
                return base.VisitClassType(t, data);
            };
        }

        public IEnumerable<DirectoryInfo> Run(Parser.Program program, TypeChecker.Program tcprog, DirectoryInfo dir, IEnumerable<ILibrary> libraries, IEnumerable<Bytecode.IManifest> manifests, Project.NomProject project, bool byFile = false, bool omitUntypedInterfaces = false)
        {
            IEnumerable<IEnumerable<IFullDevolutionVersion>> configs;
            if (byFile)
            {
                configs = GenerateFileBasedConfigs(program, tcprog, omitUntypedInterfaces);
            }
            else
            {
                configs = GenerateAllConfigs(program, tcprog, omitUntypedInterfaces);
            }
            var boundedArguments = BoundedArgumentVisitor.CollectFrom(program);
            List<(Parser.Program, DirectoryInfo, string)> progs = new List<(Parser.Program, DirectoryInfo, string)>();
            foreach (var manifest in manifests)
            {
                foreach (var ifc in manifest.Interfaces)
                {
                    ifc.FileName = "../" + ifc.FileName;
                }
                foreach (var cls in manifest.Classes)
                {
                    cls.FileName = "../" + cls.FileName;
                }
            }
            foreach (var config in configs)
            {

                foreach (var version in config)
                {
                    version.Reset();
                }
                var configname = String.Concat(config.OrderBy(x => x.InterfaceObject.FullQualifiedName).Select(x => x.ToString()));
                Console.Write("Configuration " + configname);
                Console.Write(": Generating...");
                var data = ProcessDevolutionConfiguration(config, tcprog, boundedArguments);
                CollectionVisitor.Instance.VisitProgram(program, data);
                var nprog = FullDevolutionVisitor.Instance.VisitProgram(program, data);
                //Queue<IFullDevolutionVersion> vpq = new Queue<IFullDevolutionVersion>(config);
                //while (vpq.Count > 0)
                //{
                //    var dv = vpq.Dequeue();
                //    try
                //    {
                //        dv.ProcessReplacements();
                //    }
                //    catch (UnreplacedReplacementExprException)
                //    {
                //        vpq.Enqueue(dv);
                //    }
                //}
                var validityData = new ValidityCheckData(data);
                CheckValidityVisitor.Instance.VisitProgram(nprog, validityData);
                if (validityData.IsValid && data.IsValid)
                {
                    var subdir = dir.CreateSubdirectory(".BM_" + configname);
                    nprog.Output(subdir);
                    foreach (var manifest in manifests)
                    {
                        manifest.Emit(s => new FileInfo(subdir.FullName + "/" + manifest.ProgramName + ".manifest").OpenWrite());
                    }
                    progs.Add((nprog, subdir, configname));
                    Console.WriteLine("DONE!");
                }
                else
                {
                    Console.WriteLine("INVALID CONFIGURATION... DROPPED!");
                }
            }

            foreach (var prog in progs)
            {
                var nprog = prog.Item1;
                var subdir = prog.Item2;
                var configname = prog.Item3;
                Console.Write("Configuration " + configname);
                Console.Write(": Type-Checking...");
                try
                {
                    Nom.TypeChecker.Program tcprog2 = TypeCheckProgram(nprog, project.Name, libraries);
                    Nom.TypeChecker.TypeCheckLookup<Nom.Language.IType, Nom.Language.ITypeArgument> tcl = new TypeCheckLookup<Nom.Language.IType, Nom.Language.ITypeArgument>(tcprog2);
                    var mainClassType = tcl.GetChild(new RefQName(true, new List<Nom.IArgIdentifier<Identifier, Nom.Parser.IType>>() { new RefIdentifier(new Identifier(project.MainClassName), new List<Nom.Parser.IType>()) }).Transform(arg => arg.Transform(n => n.Name, t => (Nom.Language.IType)Nom.Language.BotType.Instance))).Visit(new Nom.Language.ParamRefVisitor<object, Nom.Language.ClassType, Nom.Language.IType>(
                        (ns, arg) => throw new Exception(),
                        (ifc, arg) => throw new Exception(),
                        (cls, arg) => new Nom.Language.ClassType(cls.Element, cls.PArguments.Transform<Nom.Language.ITypeArgument>(x => x))));
                    //Bytecode.Manifest manifest = new Bytecode.Manifest(mainClassType.ReferenceName.InjectOptional(), packagename, new List<Bytecode.IManifest.LibraryDependency>(), new List<Bytecode.IManifest.ClassInfo>(), new List<Bytecode.IManifest.InterfaceInfo>());
                    //new Bytecode.Manifest(Nom.Optional<Nom.Language.ClassType>.Inject(mainClassType), packagename, new Dictionary<ulong, Nom.Language.ILibrary>());
                    Console.Write(" Generating Bytecode...");
                    Project.NomProject clonedProj = new Project.NomProject(project);
                    clonedProj.MainClassName = mainClassType.Class.FullQualifiedName;
                    Nom.Bytecode.AssemblyUnit au = GenerateBytecode(tcprog2, clonedProj);
                    au.EmitToPath(subdir);
                    //Console.Write(" Emitting Manifest...");
                    //manifest.Emit(subdir.FullName);
                    Console.WriteLine("DONE!");
                }
                catch (ListableException e)
                {
                    Console.WriteLine("FAILED: " + e.Message);
                }
            }
            return progs.Select(p => p.Item2);
        }

        static Nom.TypeChecker.Program TypeCheckProgram(Nom.Parser.Program program, string packagename, IEnumerable<ILibrary> libraries)
        {
            TypeChecker.TypeChecker tc = new TypeChecker.TypeChecker();
            return tc.TypeCheck(program, libraries, packagename);
        }


        static internal Nom.Bytecode.AssemblyUnit GenerateBytecode(Nom.TypeChecker.Program program, Project.NomProject project)
        {
            Bytecode.CodeGenerator cg = new Bytecode.CodeGenerator();
            return cg.GenerateBytecode(program, project);
        }

        private IEnumerable<IEnumerable<IFullDevolutionVersion>> GenerateFileBasedConfigs(Parser.Program program, TypeChecker.Program tcprog, bool omitUntypedInterfaces = false)
        {
            var interfaces = tcprog.GlobalNamespace.AllInterfaces();
            var classes = tcprog.GlobalNamespace.AllClasses();
            var objectUsers = ObjectUseVisitor.ClassesThatUseTheirObject(program);

            Dictionary<IClassSpec, List<ClassDevolutionKind>> classKinds = new Dictionary<IClassSpec, List<ClassDevolutionKind>>();
            Dictionary<IInterfaceSpec, List<InterfaceDevolutionKind>> interfaceKinds = new Dictionary<IInterfaceSpec, List<InterfaceDevolutionKind>>();
            IEnumerable<IEnumerable<IFullDevolutionVersion>> configs = new List<IEnumerable<IFullDevolutionVersion>>() { new List<IFullDevolutionVersion>() };

            foreach (var codefile in program.CodeFiles)
            {
                List<IClassSpec> cfclasses = new List<IClassSpec>();
                List<IInterfaceSpec> cfinterfaces = new List<IInterfaceSpec>();
                DevolutionFileVisitor.Instance.VisitCodeFile(codefile, (cfclasses, cfinterfaces));

                List<IEnumerable<IFullDevolutionVersion>> cfconfigs = new List<IEnumerable<IFullDevolutionVersion>>() { new List<IFullDevolutionVersion>() };

                if (cfclasses.Count > 0)
                {
                    List<IEnumerable<IFullDevolutionVersion>> cfcconfigs = new List<IEnumerable<IFullDevolutionVersion>>();
                    List<IClassSpec> structifiables = new List<IClassSpec>();
                    List<IClassSpec> lambdaifiables = new List<IClassSpec>();

                    List<IFullDevolutionVersion> typedNominals = new List<IFullDevolutionVersion>();
                    List<IFullDevolutionVersion> untypedNominals = new List<IFullDevolutionVersion>();
                    foreach (var cls in cfclasses)
                    {
                        typedNominals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalTyped));
                        untypedNominals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalUntyped));
                        //if (cls.StaticFields.Count() == 0 && cls.StaticMethods.Count() == 0)
                        //{
                        if (cls.Methods.Count() == 1 && cls.Methods.Single().Name.Length == 0 && !objectUsers.Contains(cls))
                        {
                            lambdaifiables.Add(cls);
                        }
                        else if (cls.Fields.Count() > 0 || cls.Methods.Count() > 0)
                        {
                            structifiables.Add(cls);
                        }
                        //}
                    }
                    cfcconfigs.Add(typedNominals);
                    cfcconfigs.Add(untypedNominals);

                    if (structifiables.Count + lambdaifiables.Count > 0)
                    {
                        //List<IFullDevolutionVersion> typedStructurals = new List<IFullDevolutionVersion>();
                        List<IFullDevolutionVersion> untypedStructurals = new List<IFullDevolutionVersion>();
                        //List<IFullDevolutionVersion> dictionaryStructurals = new List<IFullDevolutionVersion>();
                        foreach (var cls in cfclasses)
                        {
                            if (lambdaifiables.Contains(cls))
                            {
                                //typedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.LambdaTyped));
                                untypedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.Lambda));
                            }
                            else if (structifiables.Contains(cls))
                            {
                                //typedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.StructTyped));
                                untypedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.Struct));
                                //dictionaryStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.StructDictionary));
                            }
                            else
                            {
                                //typedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalTyped));
                                untypedStructurals.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalUntyped));
                            }
                        }
                        //cfcconfigs.Add(typedStructurals);
                        cfcconfigs.Add(untypedStructurals);
                        //cfcconfigs.Add(dictionaryStructurals);
                    }
                    cfconfigs = (cfconfigs.Select(cfc => cfcconfigs.Select(cfcc => cfc.Concat(cfcc)))).Flatten().ToList();
                }
                if (cfinterfaces.Count > 0)
                {
                    List<IEnumerable<IFullDevolutionVersion>> cficonfigs = new List<IEnumerable<IFullDevolutionVersion>>();
                    List<IFullDevolutionVersion> typedNominals = new List<IFullDevolutionVersion>();
                    List<IFullDevolutionVersion> untypedNominals = new List<IFullDevolutionVersion>();
                    List<IFullDevolutionVersion> removeds = new List<IFullDevolutionVersion>();
                    foreach (var ifc in cfinterfaces)
                    {
                        typedNominals.Add(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Typed));
                        untypedNominals.Add(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Untyped));
                        removeds.Add(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Removed));
                    }
                    cficonfigs.Add(typedNominals);
                    if (!omitUntypedInterfaces)
                    {
                        cficonfigs.Add(untypedNominals);
                    }
                    cficonfigs.Add(removeds);
                    cfconfigs = (cfconfigs.Select(cfc => cficonfigs.Select(cfcc => cfc.Concat(cfcc)))).Flatten().ToList();
                }
                configs = (configs.Select(cc => cfconfigs.Select(cfc => cc.Concat(cfc)))).Flatten().ToList();
            }
            return configs;
        }

        private class DevolutionFileVisitor : CheckingVisitor<(IList<IClassSpec>, IList<IInterfaceSpec>)>
        {
            public static DevolutionFileVisitor Instance { get; } = new DevolutionFileVisitor();
            private DevolutionFileVisitor() { }

            public override Func<ClassDef, (IList<IClassSpec>, IList<IInterfaceSpec>), object> VisitClassDef => (cd, data) =>
            {
                data.Item1.Add(cd.Annotation as IClassSpec);
                return base.VisitClassDef(cd, data);
            };

            public override Func<InterfaceDef, (IList<IClassSpec>, IList<IInterfaceSpec>), object> VisitInterfaceDef => (idef, data) =>
            {
                data.Item2.Add(idef.Annotation);
                return base.VisitInterfaceDef(idef, data);
            };
        }

        private IEnumerable<IEnumerable<IFullDevolutionVersion>> GenerateAllConfigs(Parser.Program program, TypeChecker.Program tcprog, bool omitUntypedInterfaces = false)
        {
            var interfaces = tcprog.GlobalNamespace.AllInterfaces();
            var classes = tcprog.GlobalNamespace.AllClasses();
            var objectUsers = ObjectUseVisitor.ClassesThatUseTheirObject(program);


            List<IClassSpec> structifiables = new List<IClassSpec>();
            List<IClassSpec> lambdaifiables = new List<IClassSpec>();

            foreach (var cls in classes)
            {
                //if (cls.StaticFields.Count() == 0 && cls.StaticMethods.Count() == 0 && cls.Classes.Count() == 0 && cls.Interfaces.Count() == 0)
                //{
                if (cls.Methods.Count() == 1 && cls.Methods.Single().Name.Length == 0 && !objectUsers.Contains(cls))
                {
                    lambdaifiables.Add(cls);
                }
                else if (cls.Fields.Count() > 0 || cls.Methods.Count() > 0)
                {
                    structifiables.Add(cls);
                }
                //}
            }

            IEnumerable<IEnumerable<IFullDevolutionVersion>> configs = new List<IEnumerable<IFullDevolutionVersion>>() { new List<IFullDevolutionVersion>() };

            foreach (var cls in classes)
            {
                List<IFullDevolutionVersion> clsVersions = new List<IFullDevolutionVersion>();
                clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalTyped));
                clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.NominalUntyped));
                if (structifiables.Contains(cls))
                {
                    //clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.StructTyped));
                    //clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.StructUntyped));
                    clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.Struct));
                }
                if (lambdaifiables.Contains(cls))
                {
                    //clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.LambdaTyped));
                    //clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.LambdaUntyped));
                    clsVersions.Add(new ClassDevolutionVersion(cls, ClassDevolutionKind.Lambda));
                }
                configs = clsVersions.Select(clsv => configs.Select(v => v.Cons(clsv).ToList())).Flatten().ToList();
            }
            foreach (var ifc in interfaces)
            {
                configs = configs.Select(v => v.Cons(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Typed)).ToList())
                    .Concat(
                    (!omitUntypedInterfaces) ?
                    configs.Select(v => v.Cons(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Untyped)).ToList()) :
                    new List<List<IFullDevolutionVersion>>()
                    ).Concat(
                    configs.Select(v => v.Cons(new InterfaceDevolutionVersion(ifc, InterfaceDevolutionKind.Removed)).ToList())).ToList();
            }

            return configs;
        }

        private class FullDevolutionVersionVisitor<Arg, Ret> : IFullDevolutionVersionVisitor<Arg, Ret>
        {
            public FullDevolutionVersionVisitor()
            {

            }

            public Func<ClassDevolutionVersion, Arg, Ret> VisitClassDevolutionVersion { get; set; }

            public Func<InterfaceDevolutionVersion, Arg, Ret> VisitInterfaceDevolutionVersion { get; set; }
        }

        private FullDevolutionData ProcessDevolutionConfiguration(IEnumerable<IFullDevolutionVersion> config, TypeChecker.Program tcprog, ILookup<IInterfaceSpec, (INamedType, Language.IType, IParameterizedSpec)> boundedArguments)
        {
            Dictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)> signatures = new Dictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)>();
            Dictionary<IInterfaceSpec, IFullDevolutionVersion> versions = new Dictionary<IInterfaceSpec, IFullDevolutionVersion>();

            foreach (var version in config)
            {
                versions[version.InterfaceObject] = version;
            }
            var all = tcprog.GlobalNamespace.AllInterfaces().Concat(tcprog.GlobalNamespace.AllClasses()).ToList();
            foreach (var ifc in all)
            {
                foreach (var method in ifc.Methods)
                {
                    if (!signatures.ContainsKey(method))
                    {
                        if ((!versions.ContainsKey(ifc)) || (versions[ifc].IsRelevantForInheritance))
                        {
                            var linkedMethods = GetLinkedMethods(method, all.Where(x => (!versions.ContainsKey(x)) || versions[x].IsRelevantForInheritance), versions);
                            var roots = linkedMethods.Where(lm => lm.Item2 /*&& versions[lm.Item1.Container as IInterfaceSpec].IsRelevantForInheritance*/).Select(lm => lm.Item1);
                            if (roots.All(r => versions.ContainsKey(r.Container as IInterfaceSpec) && versions[r.Container as IInterfaceSpec].IsUntyped))
                            {
                                foreach (var m in linkedMethods)
                                {
                                    signatures[m.Item1] = (m.Item1.Parameters.Entries.Select(t => new Language.DynamicType()), new Language.DynamicType());
                                }
                            }
                            else
                            {
                                foreach (var m in linkedMethods)
                                {
                                    signatures[m.Item1] = (m.Item1.Parameters.Entries.Select(ps => ps.Type), m.Item1.ReturnType);
                                }
                            }
                        }
                        else
                        {
                            //signatures[method] = (method.Parameters.Entries.Select(p => p.Type), method.ReturnType);
                        }
                    }
                }
            }
            var data = new FullDevolutionData(signatures, versions, boundedArguments);
            foreach (var ifc in all.Where(ifc => versions.ContainsKey(ifc) && versions[ifc].IsRelevantForInheritance))
            {
                foreach (var method in ifc.Methods)
                {
                    signatures[method] = ConvertSignature(method, ifc, data);
                }
            }
            return data;
        }

        //The signature of a method of ifc for the configuration. The conversion can change the types of a method or
        //of the methods that it implements, but not both. It still has to accept all their arguments and return what
        //they return, so it takes over their type where its own does not fit any more
        private static (IEnumerable<Language.IType>, Language.IType) ConvertSignature(IMethodSpec method, IInterfaceSpec ifc, IFullDevolutionData data)
        {
            var conversion = FullDevolutionVisitor.TypeConversionVisitor.Instance;
            (List<Language.IType>, Language.IType) Convert(IMethodSpec m)
            {
                var (parameters, returns) = data.Signatures.TryGetValue(m, out var signature) ? signature : (m.Parameters.Entries.Select(ps => ps.Type), m.ReturnType);
                return (parameters.Select(tp => tp.Visit(conversion, data)).ToList(), returns.Visit(conversion, data));
            }
            var (parameters, returns) = Convert(method);
            foreach (var parent in ifc.GetParamRef<IInterfaceSpec, Language.IType>().AllSuperNameds().Where(p => !data.Versions.ContainsKey(p.Element) || data.Versions[p.Element].IsRelevantForInheritance))
            {
                var arguments = parent.Substitutions.Transform(x => x.AsType);
                //an interface also lists the methods that it inherits, as copies that have no signature in data. The
                //interface that declares them is one of the parents too
                foreach (var implemented in parent.Element.Methods.Where(m => m.Container == parent.Element && method.Overrides(m, arguments)))
                {
                    var (iparameters, ireturns) = Convert(implemented);
                    //the type parameters of the two methods can have different names
                    var environment = parent.Substitutions.Push(implemented.TypeParameters, method.TypeParameters.Select(tps => new TypeVariable(tps)));
                    Language.IType InMethod(Language.IType tp) => ((ISubstitutable<Language.IType>)tp).Substitute(environment);
                    parameters = parameters.Zip(iparameters.Select(InMethod), (own, other) => other.IsSubtypeOf(own) ? own : other).ToList();
                    returns = returns.IsSubtypeOf(InMethod(ireturns)) ? returns : InMethod(ireturns);
                }
            }
            return (parameters, returns);
        }

        private IEnumerable<(IMethodSpec, bool)> GetLinkedMethods(IMethodSpec ms, IEnumerable<IInterfaceSpec> all, IDictionary<IInterfaceSpec, IFullDevolutionVersion> versions)
        {
            Queue<IMethodSpec> processQueue = new Queue<IMethodSpec>();
            List<IMethodSpec> results = new List<IMethodSpec>() { ms };
            List<IMethodSpec> roots = new List<IMethodSpec>() { };
            processQueue.Enqueue(ms);

            while (processQueue.Count > 0)
            {
                var item = processQueue.Dequeue();
                var container = item.Container as IInterfaceSpec;

                if (versions.ContainsKey(item.Container as IInterfaceSpec) && versions[item.Container as IInterfaceSpec].IsRelevantForInheritance)
                {
                    var parents = container.GetParamRef<IInterfaceSpec, Language.IType>().AllSuperNameds().Where(ifc => (!versions.ContainsKey(ifc.Element)) || versions[ifc.Element].IsRelevantForInheritance);
                    bool foundOverridden = false;
                    foreach (var parent in parents)
                    {
                        var substs = parent.Substitutions.Transform(x => x.AsType);
                        foreach (var method in parent.Element.Methods)
                        {
                            if (item.Overrides(method, substs))
                            {
                                foundOverridden = true;
                                if (!results.Contains(method))
                                {
                                    processQueue.Enqueue(method);
                                    results.Add(method);
                                }
                            }
                        }
                    }
                    if (!foundOverridden)
                    {
                        roots.Add(item);
                    }
                    var children = all.Where(ifc => versions.ContainsKey(ifc) && versions[ifc].IsRelevantForInheritance && ifc.GetParamRef<IInterfaceSpec, Language.IType>().AllSuperNameds().Any(sn => sn.Element == ifc)).Select(ifc => ifc.GetParamRef<IInterfaceSpec, Language.IType>().AllSuperNameds().Single(sn => sn.Element == ifc));
                    foreach (var child in children)
                    {
                        var substs = child.AllSuperNameds().Single(sn => sn.Element == container).Substitutions.Transform(x => x.AsType);
                        foreach (var method in child.Element.Methods)
                        {
                            if (method.Overrides(item, substs))
                            {
                                if (!results.Contains(method))
                                {
                                    processQueue.Enqueue(method);
                                    results.Add(method);
                                }
                            }
                        }
                    }
                }
                else
                {
                    roots.Add(item);
                }
            }
            return results.Select(r => (r, roots.Contains(r)));
        }


        internal interface IFullDevolutionData
        {
            IDictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)> Signatures { get; }
            IDictionary<IInterfaceSpec, IFullDevolutionVersion> Versions { get; }
            void RegisterMethodDecl(MethodDecl md);
            void RegisterMethodDef(MethodDef md);
            void RegisterConstructor(Constructor cd);
            void RegisterField(FieldDecl fd);
            ClassDevolutionVersion ContainerDevolutionVersion { get; }

            //The type argument that takes the place of a type that the configuration does not have
            Language.IType ArgumentFor(INamedType type);
            //false if the configuration needs a type argument that does not exist
            bool IsValid { get; }

            IFullDevolutionData CreateInContainerData(IInterfaceSpec container);
        }

        private class FullDevolutionData : IFullDevolutionData
        {
            public FullDevolutionData(IDictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)> signatures, IDictionary<IInterfaceSpec, IFullDevolutionVersion> versions, ILookup<IInterfaceSpec, (INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)> boundedArguments)
            {
                Signatures = signatures;
                Versions = versions;
                BoundedArguments = boundedArguments;
            }

            private ILookup<IInterfaceSpec, (INamedType Argument, Language.IType Bound, IParameterizedSpec Owner)> BoundedArguments { get; }
            //the elements of the types that ArgumentFor is working on
            private readonly HashSet<IInterfaceSpec> replacing = new HashSet<IInterfaceSpec>();

            public IDictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)> Signatures { get; }
            public IDictionary<IInterfaceSpec, IFullDevolutionVersion> Versions { get; }

            public bool IsValid { get; private set; } = true;

            //The argument is dyn, but nomc rejects dyn for a type parameter with a bound. If the program uses the type
            //for such a type parameter, and the configuration still has it, the argument is the bound. It is the same
            //everywhere in the program, also for type parameters without a bound: values of the types C<INum> and
            //C<dyn> are not compatible at run time
            public Language.IType ArgumentFor(INamedType type)
            {
                var dyn = new Language.DynamicType();
                if (!BoundedArguments.Contains(type.Element))
                {
                    return dyn;
                }
                if (!replacing.Add(type.Element))
                {
                    //T extends IComparable<T>: no type that is written down can take the place of T
                    IsValid = false;
                    return dyn;
                }
                var bounds = BoundedArguments[type.Element].Where(use => use.Argument.IsEquivalent(type) && HasBound(use.Owner))
                    .Select(use => FullDevolutionVisitor.TypeConversionVisitor.Instance.ConvertArgument(use.Bound, this)).Where(bound => !(bound is Language.DynamicType)).ToList();
                replacing.Remove(type.Element);
                if (bounds.Count == 0)
                {
                    return dyn;
                }
                var strictest = bounds.FirstOrDefault(bound => bounds.All(other => bound.IsSubtypeOf(other)));
                IsValid = IsValid && strictest != null;
                return strictest ?? dyn;
            }

            //Whether the configuration still has the type parameters of owner. A class that becomes records or lambdas
            //only keeps them for its static members, and a removed interface does not keep them
            private bool HasBound(IParameterizedSpec owner)
            {
                return !(owner is IInterfaceSpec ifc && Versions.TryGetValue(ifc, out var version) && !version.IsPresent)
                    || (owner is IClassSpec cls && (cls.StaticMethods.Any() || cls.StaticFields.Any()));
            }

            public ClassDevolutionVersion ContainerDevolutionVersion => throw new InternalException("Cannot get devolution version of container while no container exists!");

            public void RegisterConstructor(Constructor cd)
            {
                throw new InternalException("Cannot register members while no container exists!");
            }

            public void RegisterField(FieldDecl fd)
            {
                throw new InternalException("Cannot register members while no container exists!");
            }

            public void RegisterMethodDecl(MethodDecl md)
            {
                throw new InternalException("Cannot register members while no container exists!");
            }

            public void RegisterMethodDef(MethodDef md)
            {
                throw new InternalException("Cannot register members while no container exists!");
            }

            public IFullDevolutionData CreateInContainerData(IInterfaceSpec container)
            {
                return new FullDevolutionDataContainer(this, container);
            }

            private class FullDevolutionDataContainer : IFullDevolutionData
            {
                private IFullDevolutionData parent;
                private IInterfaceSpec container;
                public FullDevolutionDataContainer(IFullDevolutionData parent, IInterfaceSpec container)
                {
                    this.parent = parent;
                    this.container = container;
                }

                public IDictionary<IMethodSpec, (IEnumerable<Language.IType>, Language.IType)> Signatures => parent.Signatures;

                public IDictionary<IInterfaceSpec, IFullDevolutionVersion> Versions => parent.Versions;

                public ClassDevolutionVersion ContainerDevolutionVersion => (Versions[container] as ClassDevolutionVersion);

                public bool IsValid => parent.IsValid;
                public Language.IType ArgumentFor(INamedType type) => parent.ArgumentFor(type);

                public IFullDevolutionData CreateInContainerData(IInterfaceSpec container)
                {
                    return new FullDevolutionDataContainer(this, container);
                }

                public void RegisterConstructor(Constructor cd)
                {
                    (Versions[container] as ClassDevolutionVersion).RegisterConstructor(cd);
                }

                public void RegisterField(FieldDecl fd)
                {
                    (Versions[container] as ClassDevolutionVersion).RegisterField(fd);
                }

                public void RegisterMethodDecl(MethodDecl md)
                {
                    (Versions[container] as ClassDevolutionVersion)?.RegisterMethodDecl(md);
                }

                public void RegisterMethodDef(MethodDef md)
                {
                    var kind = (Versions[container] as ClassDevolutionVersion).Kind;
                    (Versions[container] as ClassDevolutionVersion).RegisterMethodDef(md);
                }
            }
        }


        private class FullDevolutionVisitor : ConversionVisitor<IFullDevolutionData>
        {
            //Converts a type for the configuration: an interface or class that the configuration does not have
            //becomes dyn
            public class TypeConversionVisitor : Language.ITypeVisitor<IFullDevolutionData, Language.IType>
            {
                private TypeConversionVisitor() { }
                public static TypeConversionVisitor Instance { get; } = new TypeConversionVisitor();

                //Whether the configuration does not have the interface or class of type, or that of its bound
                public static bool IsLost(Language.IType type, IFullDevolutionData data)
                {
                    return type is INamedType nt ? data.Versions.TryGetValue(nt.Element, out var version) && !version.IsPresent
                        : type is TypeVariable tv && IsLost(tv.ParameterSpec.UpperBound, data);
                }

                //Converts a type argument. A type parameter stays, also if its bound is lost
                public Language.IType ConvertArgument(Language.IType type, IFullDevolutionData data)
                {
                    return type is TypeVariable ? type : IsLost(type, data) ? data.ArgumentFor((INamedType)type) : type.Visit(this, data);
                }

                //The result is arguments itself if nothing changes
                public ITypeEnvironment<ITypeArgument> ConvertArguments(ITypeEnvironment<ITypeArgument> arguments, IFullDevolutionData data)
                {
                    var converted = arguments.Transform<ITypeArgument>(type => ConvertArgument(type.AsType, data));
                    return arguments.All(argument => converted[argument.Key] == argument.Value) ? arguments : converted;
                }

                private Language.IType VisitNamedType(INamedType t, IFullDevolutionData data, Func<ITypeEnvironment<ITypeArgument>, Language.IType> withArguments)
                {
                    if (IsLost(t, data))
                    {
                        return new Language.DynamicType();
                    }
                    var substitutions = t.Substitutions;
                    var arguments = ConvertArguments(substitutions, data);
                    return arguments == substitutions ? t : withArguments(arguments);
                }

                public Func<Language.ClassType, IFullDevolutionData, Language.IType> VisitClassType => (t, data) =>
                    VisitNamedType(t, data, arguments => new Language.ClassType(t.Class, arguments));

                public Func<InterfaceType, IFullDevolutionData, Language.IType> VisitInterfaceType => (t, data) =>
                    VisitNamedType(t, data, arguments => new InterfaceType(t.Element, arguments));

                public Func<BotType, IFullDevolutionData, Language.IType> VisitBotType => (t, data) => t;

                public Func<TopType, IFullDevolutionData, Language.IType> VisitTopType => (t, data) => t;

                public Func<Language.MaybeType, IFullDevolutionData, Language.IType> VisitMaybeType => (t, data) =>
                {
                    var pt = t.PotentialType.Visit(this, data);
                    return pt == t.PotentialType ? t : new Language.MaybeType(pt);
                };

                public Func<Language.ProbablyType, IFullDevolutionData, Language.IType> VisitProbablyType => (t, data) =>
                {
                    var pt = t.PotentialType.Visit(this, data);
                    return pt == t.PotentialType ? t : new Language.ProbablyType(pt);
                };

                //without its bound, nothing is known about the values of a type parameter, and nomc rejects every
                //call on them; they are used like those of the bound, which has become dyn
                public Func<TypeVariable, IFullDevolutionData, Language.IType> VisitTypeVariable => (t, data) => IsLost(t, data) ? new Language.DynamicType() : (Language.IType)t;

                public Func<Language.DynamicType, IFullDevolutionData, Language.IType> VisitDynamicType => (t, data) => t;
            }

            public static FullDevolutionVisitor Instance { get; } = new FullDevolutionVisitor();
            protected FullDevolutionVisitor() { }
            //public override Func<IArgIdentifier<Identifier, Parser.IType>, IFullDevolutionData, RefIdentifier> VisitRefIdentifier => (ri, data) => ri as RefIdentifier ?? new RefIdentifier(ri.Name, ri.Arguments, ri.Name.Locs);
            //public override Func<IArgIdentifier<Identifier, TypeArgDecl>, IFullDevolutionData, DeclIdentifier> VisitDeclIdentifier => (di, data) => di as DeclIdentifier ?? new DeclIdentifier(di.Name, di.Arguments, di.Name.Locs);
            public override Func<InheritanceDecl, IFullDevolutionData, InheritanceDecl> VisitInheritanceDecl => (ihd, data) =>
            {
                return ihd;
            };
            public override Func<IArgIdentifier<Identifier, Parser.IType>, IFullDevolutionData, RefIdentifier> VisitRefIdentifier => (ri, data) =>
            {
                bool different = false;
                List<Parser.IType> args = new List<Parser.IType>();
                foreach (var arg in ri.Arguments)
                {
                    var tp = arg.Annotation;
                    var ntp = TypeConversionVisitor.Instance.ConvertArgument(tp, data);
                    if (tp != ntp)
                    {
                        different = true;
                        args.Add(ntp.ToParserType(arg.Locs));
                    }
                    else
                    {
                        args.Add(arg);
                    }
                }
                if (different)
                {
                    return new RefIdentifier(ri.Name, args, ri.Name.Locs);
                }
                return ri as RefIdentifier ?? new RefIdentifier(ri.Name, ri.Arguments, ri.Name.Locs);
            };
            public override Func<RefIdentExpr, IFullDevolutionData, IExpr> VisitRefIdentExpr => (e, data) =>
            {
                var accessor = AsReceiver(e.Accessor, e.Accessor.Visit(this, data), data);
                var ident = VisitRefIdentifier(e.Identifier, data);
                return accessor == e.Accessor && ident == e.Identifier ? e : new RefIdentExpr(accessor, ident);
            };
            public override Func<CallExpr, IFullDevolutionData, IExpr> VisitCallExpr => (e, data) =>
            {
                var ne = (CallExpr)base.VisitCallExpr(e, data);
                var receiver = AsReceiver(e.Receiver, ne.Receiver, data);
                return receiver == ne.Receiver ? ne : new CallExpr(receiver, ne.Args, e.Locs);
            };
            //nomc rejects calls on a value whose type is a type parameter without a bound. If the bound is lost, the
            //result of a call can have such a type, so it goes through a variable of type dyn. ne is the converted e
            private IExpr AsReceiver(IExpr e, IExpr ne, IFullDevolutionData data)
            {
                if (e is CallExpr call && call.TypeAnnotation?.Annotation is TypeVariable type && TypeConversionVisitor.IsLost(type, data) && ReturnsTypeParameter(call, data))
                {
                    var result = new Identifier(GetFreshVarID());
                    return new LetExpr(new StructFieldDecl(new Parser.DynamicType(e.Locs) { Annotation = new Language.DynamicType() }, result, ne), new IdentExpr(result), e.Locs);
                }
                return ne;
            }
            //Whether the result of a call still has the type parameter as its type after the conversion
            private bool ReturnsTypeParameter(CallExpr call, IFullDevolutionData data)
            {
                if (call.Receiver is RefIdentExpr method && IsThis(method.Accessor))
                {
                    return method.Annotation?.Element is IMethodSpec spec && data.Signatures.TryGetValue(spec, out var signature) && signature.Item2 is TypeVariable;
                }
                return VariablesHaveTypes;
            }
            protected virtual bool VariablesHaveTypes => true;
            public override Func<TypeArgDecl, IFullDevolutionData, TypeArgDecl> VisitTypeArgDecl => (tad, data) =>
            {
                var bound = tad.UpperBound?.Annotation;
                var nbound = bound == null ? null : TypeConversionVisitor.Instance.ConvertArgument(bound, data);
                if (nbound == bound)
                {
                    return tad;
                }
                return new TypeArgDecl(tad.Name, nbound is Language.DynamicType ? null : nbound.ToParserType(tad.UpperBound.Locs), tad.LowerBound, tad.Locs);
            };

            public override Func<Parser.ClassType, IFullDevolutionData, Parser.IType> VisitClassType => (ct, data) =>
            {
                var type = ct.Annotation.Visit(TypeConversionVisitor.Instance, data);
                return type == ct.Annotation ? ct : type.ToParserType(ct.Locs);
            };
            public override Func<MethodDecl, IFullDevolutionData, MethodDecl> VisitMethodDecl => (md, data) =>
            {
                if (data.Signatures.ContainsKey(md.Annotation))
                {
                    var sig = data.Signatures[md.Annotation];
                    bool different = false;
                    var args = VisitList(sig.Item1.Zip(md.Args, (tp, vd) => new VarDecl(vd.Name, tp.ToParserType(vd.Locs), vd.Locs)), data, VisitVarDecl, ref different);
                    var returns = sig.Item2.ToParserType(md.Returns.Locs);
                    var nmd = new MethodDecl(md.Visibility, md.IsCallTarget, VisitDeclIdentifier(md.Name, data), args, returns, md.Locs);
                    //data.RegisterMethodDecl(nmd);
                    return nmd;
                }
                else
                {
                    return base.VisitMethodDecl(md, data);
                }
            };
            //a method of a record literal has no annotation and no signature in data: its types are converted
            //like the other types in the code around it
            public override Func<MethodDef, IFullDevolutionData, MethodDef> VisitMethodDef => (md, data) =>
            {
                if (md.Annotation != null && data.Signatures.ContainsKey(md.Annotation))
                {
                    var sig = data.Signatures[md.Annotation];
                    bool different = false;
                    var args = VisitList(sig.Item1.Zip(md.Args, (tp, vd) => new VarDecl(vd.Name, tp.ToParserType(vd.Locs), vd.Locs)), data, VisitVarDecl, ref different);
                    var returns = sig.Item2.ToParserType(md.Returns.Locs);
                    var code = md.Code.Visit(this, data).AsBlock();
                    var nmd = new MethodDef(md.IsFinal, md.IsVirtual, md.IsOverride, md.IsCallTarget, md.Visibility, VisitDeclIdentifier(md.Name, data), args, returns, code, md.Locs);
                    //data.RegisterMethodDef(nmd);
                    return nmd;
                }
                else
                {
                    return base.VisitMethodDef(md, data);
                }
            };

            public override Func<FieldDecl, IFullDevolutionData, FieldDecl> VisitFieldDecl => (md, data) =>
            {
                var nfd = base.VisitFieldDecl(md, data);
                //data.RegisterField(nfd);
                return nfd;
            };


            public override Func<Constructor, IFullDevolutionData, Constructor> VisitConstructorDef => (cd, data) =>
            {
                var ncd = base.VisitConstructorDef(cd, data);
                //data.RegisterConstructor(ncd);
                return ncd;
            };

            private static IEnumerable<ClassDevolutionKind> classRetainKinds = new ClassDevolutionKind[] { ClassDevolutionKind.NominalTyped, ClassDevolutionKind.NominalUntyped };
            public override Func<Namespace, IFullDevolutionData, Namespace> VisitNamespaceDef => (ns, data) =>
            {
                var ret = base.VisitNamespaceDef(ns, data);
                return new Namespace(ns.Name,
                    ret.Interfaces.Where(iface => (data.Versions[iface.Annotation] as InterfaceDevolutionVersion).Kind != InterfaceDevolutionKind.Removed).ToList(),
                    ret.Classes.Where(cls => classRetainKinds.Contains((data.Versions[cls.Annotation] as ClassDevolutionVersion).Kind) || cls.StaticMethods.Count() > 0 || cls.StaticFields.Count() > 0).ToList(),
                    ret.Namespaces,
                    ns.Locs);
            };

            public override Func<CodeFile, IFullDevolutionData, CodeFile> VisitCodeFile => (cf, data) =>
            {
                var ret = base.VisitCodeFile(cf, data);
                return new CodeFile(ret.FileName, ret.Usings, ret.Interfaces.Where(iface => (data.Versions[iface.Annotation] as InterfaceDevolutionVersion).Kind != InterfaceDevolutionKind.Removed).ToList(),
                    ret.Classes.Where(cls => classRetainKinds.Contains((data.Versions[cls.Annotation] as ClassDevolutionVersion).Kind) || cls.StaticMethods.Count() > 0 || cls.StaticFields.Count() > 0).ToList(),
                    ret.Namespaces);
            };

            protected virtual IExpr ProcessStructuralReplacement(NewExpr e, IFullDevolutionData data, ClassDevolutionVersion codeVersion)
            {
                return codeVersion.GenerateTypedReplacement(e, data);
            }

            public override Func<NewExpr, IFullDevolutionData, IExpr> VisitNewExpr => (e, data) =>
            {
                if (data.Versions.ContainsKey(e.Annotation.Element))
                {
                    var version = data.Versions[e.Annotation.Element] as ClassDevolutionVersion;
                    switch (version.Kind)
                    {
                        case ClassDevolutionKind.NominalTyped:
                        case ClassDevolutionKind.NominalUntyped:
                            return base.VisitNewExpr(e, data);
                        //the replacement visits the arguments of e itself; visiting them here as well
                        //would double the time with every level of nested new expressions
                        case ClassDevolutionKind.StructTyped:
                        case ClassDevolutionKind.StructUntyped:
                        case ClassDevolutionKind.StructDictionary:
                        case ClassDevolutionKind.LambdaTyped:
                        case ClassDevolutionKind.LambdaUntyped:
                        case ClassDevolutionKind.Lambda:
                        case ClassDevolutionKind.Struct:
                            return ProcessStructuralReplacement(e, data, version);
                        //version.GenerateTypedReplacement(ne);
                        //var re = new ReplacementExpr(ne,version);
                        //version.RegisterReplacement(re);
                        //return re;
                        default:
                            throw new NotImplementedException();
                    }
                }
                return base.VisitNewExpr(e, data);
            };

            public override Func<ClassDef, IFullDevolutionData, ClassDef> VisitClassDef => (cd, data) =>
            {
                var version = data.Versions[cd.Annotation] as ClassDevolutionVersion;
                switch (version.Kind)
                {
                    case ClassDevolutionKind.NominalTyped:
                    case ClassDevolutionKind.StructTyped:
                    case ClassDevolutionKind.LambdaTyped:
                        var ret = base.VisitClassDef(cd, data.CreateInContainerData(cd.Annotation));
                        if (cd.Implements.Any(impl => data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance))
                        {
                            ret = new ClassDef(ret.Name, ret.SuperClass, ret.Implements.Where(impl => !(data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance)), ret.ImplementedMethods, ret.Fields, ret.Constructors, ret.StaticFields, ret.StaticMethods, ret.Instances, ret.IsFinal, ret.Visibility, ret.IsAbstract, ret.IsPartial, ret.IsShape, ret.IsMaterial, ret.Interfaces, ret.Classes, ret.Locs, ret.IsSpecial);
                        }
                        ret.Annotation = cd.Annotation;
                        return ret;
                    case ClassDevolutionKind.NominalUntyped:
                    case ClassDevolutionKind.StructUntyped:
                    case ClassDevolutionKind.LambdaUntyped:
                    case ClassDevolutionKind.StructDictionary:
                        ret = FullDevolutionVisitorUntyped.Instance.VisitClassDef(cd, data.CreateInContainerData(cd.Annotation));
                        if (cd.Implements.Any(impl => data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance))
                        {
                            ret = new ClassDef(ret.Name, ret.SuperClass, ret.Implements.Where(impl => !(data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance)), ret.ImplementedMethods, ret.Fields, ret.Constructors, ret.StaticFields, ret.StaticMethods, ret.Instances, ret.IsFinal, ret.Visibility, ret.IsAbstract, ret.IsPartial, ret.IsShape, ret.IsMaterial, ret.Interfaces, ret.Classes, ret.Locs, ret.IsSpecial);
                        }
                        ret.Annotation = cd.Annotation;
                        return ret;
                    case ClassDevolutionKind.Lambda:
                    case ClassDevolutionKind.Struct:
                        {
                            var newData = data.CreateInContainerData(cd.Annotation);
                            ret = base.VisitClassDef(cd, newData);
                            if (cd.Implements.Any(impl => data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance))
                            {
                                ret = new ClassDef(ret.Name, ret.SuperClass, ret.Implements.Where(impl => !(data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance)), new List<MethodDef>(), new List<FieldDecl>(), new List<Constructor>(),
                                    ret.StaticFields.Select(sf => FullDevolutionVisitorUntyped.Instance.VisitStaticFieldDecl(sf, newData)),
                                    ret.StaticMethods.Select(sm => FullDevolutionVisitorUntyped.Instance.VisitStaticMethodDef(sm, newData)), 
                                    new List<InstanceDef>(), ret.IsFinal, ret.Visibility, false, ret.IsPartial, ret.IsShape, ret.IsMaterial, ret.Interfaces, ret.Classes, ret.Locs, ret.IsSpecial);
                            }
                            else
                            {
                                ret = new ClassDef(ret.Name, ret.SuperClass, ret.Implements, new List<MethodDef>(), new List<FieldDecl>(), new List<Constructor>(), 
                                    ret.StaticFields.Select(sf => FullDevolutionVisitorUntyped.Instance.VisitStaticFieldDecl(sf, newData)),
                                    ret.StaticMethods.Select(sm => FullDevolutionVisitorUntyped.Instance.VisitStaticMethodDef(sm, newData)), 
                                    new List<InstanceDef>(), ret.IsFinal, ret.Visibility, false, ret.IsPartial, ret.IsShape, ret.IsMaterial, ret.Interfaces, ret.Classes, ret.Locs, ret.IsSpecial);
                            }
                            ret.Annotation = cd.Annotation;
                            return ret;
                        }
                    default:
                        throw new NotImplementedException();
                }
            };

            protected Func<ClassDef, IFullDevolutionData, ClassDef> BaseVisitClassDef => base.VisitClassDef;

            public override Func<InterfaceDef, IFullDevolutionData, InterfaceDef> VisitInterfaceDef => (idef, data) =>
            {
                var version = data.Versions[idef.Annotation] as InterfaceDevolutionVersion;
                switch (version.Kind)
                {
                    case InterfaceDevolutionKind.Typed:
                        var nidef = base.VisitInterfaceDef(idef, data.CreateInContainerData(idef.Annotation));
                        nidef.Annotation = idef.Annotation;
                        return nidef;
                    case InterfaceDevolutionKind.Untyped:
                        nidef = FullDevolutionVisitorUntyped.Instance.VisitInterfaceDef(idef, data.CreateInContainerData(idef.Annotation));
                        nidef.Annotation = idef.Annotation;
                        return nidef;
                    case InterfaceDevolutionKind.Removed:
                        return idef;
                    default:
                        throw new NotImplementedException();
                }
            };

            protected Func<InterfaceDef, IFullDevolutionData, InterfaceDef> BaseVisitInterfaceDef => base.VisitInterfaceDef;
        }

        private class FullDevolutionVisitorUntyped : FullDevolutionVisitor
        {
            public static new FullDevolutionVisitorUntyped Instance { get; } = new FullDevolutionVisitorUntyped();
            private FullDevolutionVisitorUntyped() { }
            protected override bool VariablesHaveTypes => false;

            public override Func<Parser.ClassType, IFullDevolutionData, Parser.IType> VisitClassType =>
                (ct, data) =>
                //{
                //    var ifc = (ct.Annotation as Nom.Language.INamedType)?.Element;
                //    if (ifc == null || !data.Versions.ContainsKey(ifc) || !data.Versions[ifc].IsPresent || ifc.Visit(new NamespaceSpecVisitor<object, bool>((o,b)=>false,(o,b)=>true,(o,b)=>false)))
                //    {
                //        return new Parser.DynamicType(ct.Locs) { Annotation = new Language.DynamicType() };
                //    }
                //    return ct; //base.VisitClassType(ct, data);
                //};
            new Parser.DynamicType(ct.Locs) { Annotation = new Language.DynamicType() };

            public override Func<ClassDef, IFullDevolutionData, ClassDef> VisitClassDef => (cd, data) =>
            {
                var ret = BaseVisitClassDef(cd, data.CreateInContainerData(cd.Annotation));
                if (cd.Implements.Any(impl => data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance))
                {
                    ret = new ClassDef(ret.Name, ret.SuperClass, ret.Implements.Where(impl => !(data.Versions.ContainsKey(impl.Annotation.Element) && !data.Versions[impl.Annotation.Element].IsRelevantForInheritance)), ret.ImplementedMethods, ret.Fields, ret.Constructors, ret.StaticFields, ret.StaticMethods, ret.Instances, ret.IsFinal, ret.Visibility, ret.IsAbstract, ret.IsPartial, ret.IsShape, ret.IsMaterial, ret.Interfaces, ret.Classes, ret.Locs, ret.IsSpecial);
                }
                ret.Annotation = cd.Annotation;
                return ret;
            };
            public override Func<InterfaceDef, IFullDevolutionData, InterfaceDef> VisitInterfaceDef => (idef, data) =>
            {
                var ret = BaseVisitInterfaceDef(idef, data.CreateInContainerData(idef.Annotation));
                ret.Annotation = idef.Annotation;
                return ret;
            };

            protected override IExpr ProcessStructuralReplacement(NewExpr e, IFullDevolutionData data, ClassDevolutionVersion codeVersion)
            {
                return codeVersion.GenerateUntypedReplacement(e, data);
            }

            //an untyped file creates library objects without type arguments. Objects of the project's own classes keep
            //them, because a class can have bounds, and typed files expect the types that they know
            public override Func<NewExpr, IFullDevolutionData, RefQName> VisitNewType => (e, data) =>
            {
                if (data.Versions.ContainsKey(e.Annotation.Element))
                {
                    return base.VisitNewType(e, data);
                }
                bool different = false;
                var name = VisitList(e.NewCall.Type, data, VisitTypeIdentifier, ref different);
                return different ? new RefQName(e.NewCall.Type.IsFromRootOnly, name, e.NewCall.Type.Locs) : e.NewCall.Type;
            };

            public override Func<InheritanceDecl, IFullDevolutionData, InheritanceDecl> VisitInheritanceDecl => (ihd, data) =>
            {
                return FullDevolutionVisitor.Instance.VisitInheritanceDecl(ihd, data);
            };
        }
        internal class ReplacementExpr : Parser.AExpr
        {
            public ReplacementExpr(IExpr original, ClassDevolutionVersion version) : base(original.Locs)
            {
                OriginalExpr = original;
                Version = version;
            }

            public ClassDevolutionVersion Version { get; }

            public IExpr Expr { get; set; }

            public IExpr OriginalExpr { get; }

            public override Parser.IType TypeAnnotation
            {
                get => Expr?.TypeAnnotation ?? OriginalExpr.TypeAnnotation;
                set => throw new Exception();
            }

            public override IEnumerable<Identifier> FreeVars => Expr?.FreeVars;

            public override void PrettyPrint(PrettyPrinter p)
            {
                if (Expr == null)
                {
                    throw new UnreplacedReplacementExprException();
                }
                Expr.PrettyPrint(p);
            }

            public override R Visit<S, R>(IExprVisitor<S, R> visitor, S state)
            {
                if (Expr == null)
                {
                    ConversionVisitor<S> vs = visitor as ConversionVisitor<S>;
                    if (vs != null)
                    {
                        return (R)vs.VisitReplacementExpr(this, state);
                    }
                    throw new UnreplacedReplacementExprException();
                }
                return Expr.Visit(visitor, state);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Nom.Parser;
using Nom.Language;
namespace Nom.TypeChecker
{
    public class Program : ILibrary
    {
        public readonly string LibraryName;
        private List<ILibrary> libraries = new List<ILibrary>() { StdLib.StdLib.Instance };

        public Program(string libraryName, IEnumerable<ILibrary> libraries)
        {
            this.LibraryName = libraryName;
            this.libraries.AddRange(libraries);
            GlobalNS = new TDNamespace(this, "", Optional<ITDNamespace>.Empty);
        }

        internal TDNamespace GlobalNS { get; }

        public string Name => LibraryName;

        public Version Version => null;
        public IEnumerable<ILibrary> Libraries => libraries;

        //type arguments can be compared with their bounds only once the inheritance is known, so
        //the checks of types that occur before that are kept here; null afterwards
        private List<Action> delayedTypeArgumentChecks = new List<Action>();

        /// <summary>
        /// Reports a type argument that does not respect the bounds of its type parameter
        /// </summary>
        internal void CheckTypeArguments<P>(IParamRef<INamespaceSpec, P> reference, IReference location) where P : ITypeArgument, ISubstitutable<P>
        {
            if (delayedTypeArgumentChecks != null)
            {
                delayedTypeArgumentChecks.Add(() => CheckTypeArguments(reference, location));
                return;
            }
            foreach (ITypeParameterSpec param in reference.Element.TypeParameters)
            {
                if (!param.IsWithinBounds(reference.Substitutions))
                {
                    throw new TypeCheckException("Type argument $1 of %0 is not a subtype of $2", location, reference.PArguments.GetType(param), ((ISubstitutable<Language.IType>)param.UpperBound).Substitute(reference.Substitutions));
                }
            }
        }

        internal void CheckDelayedTypeArguments()
        {
            var checks = delayedTypeArgumentChecks;
            delayedTypeArgumentChecks = null;
            foreach (Action check in checks)
            {
                try
                {
                    check();
                }
                catch (ListableException e)
                {
                    CompilerOutput.RegisterException(e);
                }
            }
        }

        public void AddLibrary(ILibrary lib)
        {
            libraries.Add(lib);
        }

        public INamespace GlobalNamespace => GlobalNS;
        INamespaceSpec ILibrary.GlobalNamespace => GlobalNamespace;

        public IEnumerable<IParamRef<INamespaceSpec, P>> FindVarargsChildren<P>(IArgIdentifier<string, P> name) where P : Language.ITypeArgument, ISubstitutable<P>
        {
            yield break;
        }

    }
}

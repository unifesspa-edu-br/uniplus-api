namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed record TermoDeclarado(string Codigo, int Ordem, PredicadoDnf? Exibicao, Obrigatoriedade Obrigatoriedade);

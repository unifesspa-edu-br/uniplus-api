namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed record RegrasDoTermoNaoDeclarado(int PosicaoEnviada, PredicadoDnf? Exibicao, PredicadoDnf? PredicadoDaObrigatoriedade);

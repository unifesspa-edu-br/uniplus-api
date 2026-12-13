namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Um bloco do documento que difere da versão base.</summary>
public sealed record ParteAlterada(string Codigo, string Nome, string Ponteiro);

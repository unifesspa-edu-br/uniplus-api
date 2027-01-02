namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using System.ComponentModel;

/// <summary>Um bloco do documento que difere da versão base.</summary>
public sealed record ParteAlterada(
    [property: Description("Assunto da parte, com os mesmos códigos da lista de pendências da publicação. Partes diferentes podem ter o mesmo código.")] string Codigo,
    [property: Description("Nome da parte alterada, para exibição.")] string Nome,
    [property: Description("Lugar da parte no documento (RFC 6901). A retirada da ordem de remanejamento aponta o preenchimento das vagas.")] string Ponteiro);

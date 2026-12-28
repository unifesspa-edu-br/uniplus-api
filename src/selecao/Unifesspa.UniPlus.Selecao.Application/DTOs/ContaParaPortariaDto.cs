namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>A conta achada pelo CPF, para conferir antes de incluir na portaria.</summary>
/// <param name="JaConstaNaPortaria">A pessoa já consta na portaria e não foi retirada.</param>
/// <param name="TermoAproveitado">A pessoa já tem termo verificado que serve a esta portaria: a inclusão vai sem arquivo.</param>
public sealed record ContaParaPortariaDto(string Nome, string Cpf, bool JaConstaNaPortaria, bool TermoAproveitado)
{
    public override string ToString() => nameof(ContaParaPortariaDto);
}

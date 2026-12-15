namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

public static class AssinanteMapping
{
    public static AssinanteDto ToDto(this PessoaCadastradaParaAssinar pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return new(
            pessoa.Id,
            pessoa.Nome,
            pessoa.Cpf.Mascarado,
            pessoa.UnidadeId,
            CodigoComRotulo<SituacaoDoCadastroDeAssinante>.De(pessoa.Situacao),
            pessoa.Aceite.Vigente,
            pessoa.Aceite.RevisaoAtual,
            pessoa.Aceite.PrimeiroAceiteEm,
            pessoa.Aceite.UltimoAceiteEm,
            pessoa.VersaoDoCadastro);
    }

    public static ContatosDoAssinanteDto ToContatosDto(this PessoaCadastradaParaAssinar pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return new(pessoa.Id, pessoa.Email.Valor, pessoa.Telefone.Valor);
    }
}

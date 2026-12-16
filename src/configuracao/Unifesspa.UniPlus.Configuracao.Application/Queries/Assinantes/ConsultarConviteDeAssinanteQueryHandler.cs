namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Mostra à própria pessoa o que ela vai confirmar. O nome e a unidade só são lidos depois de a referência, o CPF da conta
/// e a conta vinculada casarem; toda falha dá a mesma resposta.
/// </summary>
public static class ConsultarConviteDeAssinanteQueryHandler
{
    public static async Task<Result<ConviteDeAssinanteDto>> Handle(
        ConsultarConviteDeAssinanteQuery query, IRepositorioDosAssinantes repositorio, ConviteDeAceiteDoAssinante convite, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(convite);
        PessoaCadastradaParaAssinar? pessoa = await LocalizacaoDoConviteDeAssinante.LocalizarAsync(
            repositorio, query.Referencia, query.CpfDaConta, query.Emissor, query.CodigoDaConta, cancellationToken).ConfigureAwait(false);
        UnidadeView? unidade = pessoa is null ? null : (await convite.UnidadeAtivaAsync(pessoa.UnidadeId, "unidadeId", cancellationToken).ConfigureAwait(false)).Value;
        return pessoa is null || unidade is null
            ? Result<ConviteDeAssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.ConviteIndisponivel)
            : Result<ConviteDeAssinanteDto>.Success(new(pessoa.Nome, unidade.Nome, pessoa.Aceite.RevisaoAtual));
    }
}

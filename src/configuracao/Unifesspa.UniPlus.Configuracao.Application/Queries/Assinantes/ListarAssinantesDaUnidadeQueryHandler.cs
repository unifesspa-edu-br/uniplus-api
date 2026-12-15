namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Lista as pessoas da unidade com o CPF mascarado. A permissão é decidida antes de ler o cadastro, e a leitura de cada
/// pessoa fica registrada antes de a resposta sair (ADR-0153).
/// </summary>
public static class ListarAssinantesDaUnidadeQueryHandler
{
    public static async Task<Result<IReadOnlyList<AssinanteDto>>> Handle(
        ListarAssinantesDaUnidadeQuery query, IRepositorioDosAssinantes repositorio, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(verificador);
        DecisaoPermitida? permitida = await LeituraRegistradaDeAssinantes.PermitirAsync(query.UnidadeId, ResourceTiposConfiguracao.CadastroDeAssinantes, verificador, cancellationToken).ConfigureAwait(false);
        return permitida is null
            ? LeituraRegistradaDeAssinantes.NaoEncontrado<IReadOnlyList<AssinanteDto>>()
            : await ListarAsync(query, permitida, repositorio, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<IReadOnlyList<AssinanteDto>>> ListarAsync(
        ListarAssinantesDaUnidadeQuery query, DecisaoPermitida permitida, IRepositorioDosAssinantes repositorio, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        IReadOnlyList<PessoaCadastradaParaAssinar> pessoas = await repositorio.ListarDaUnidadeAsync(query.UnidadeId, cancellationToken).ConfigureAwait(false);
        await LeituraRegistradaDeAssinantes.RegistrarAsync(
            permitida, ResourceTiposConfiguracao.CadastroDeAssinantes, [.. pessoas.Select(static p => p.Id)], verificador, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AssinanteDto>>.Success([.. pessoas.Select(AssinanteMapping.ToDto)]);
    }
}

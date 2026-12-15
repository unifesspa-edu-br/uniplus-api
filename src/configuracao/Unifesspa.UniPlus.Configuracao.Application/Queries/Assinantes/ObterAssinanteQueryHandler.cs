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
/// Mostra uma pessoa da unidade com o CPF mascarado. A permissão é decidida antes de ler o cadastro, e a leitura fica
/// registrada por pessoa antes de a resposta sair (ADR-0153).
/// </summary>
public static class ObterAssinanteQueryHandler
{
    public static async Task<Result<AssinanteDto>> Handle(
        ObterAssinanteQuery query, IRepositorioDosAssinantes repositorio, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(verificador);
        DecisaoPermitida? permitida = await LeituraRegistradaDeAssinantes.PermitirAsync(query.UnidadeId, ResourceTiposConfiguracao.CadastroDeAssinantes, verificador, cancellationToken).ConfigureAwait(false);
        if (permitida is null)
        {
            return LeituraRegistradaDeAssinantes.NaoEncontrado<AssinanteDto>();
        }

        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorIdNaUnidadeAsync(query.Id, query.UnidadeId, cancellationToken).ConfigureAwait(false);
        await LeituraRegistradaDeAssinantes.RegistrarAsync(
            permitida, ResourceTiposConfiguracao.CadastroDeAssinantes, pessoa is null ? [] : [pessoa.Id], verificador, cancellationToken).ConfigureAwait(false);
        return pessoa is null ? LeituraRegistradaDeAssinantes.NaoEncontrado<AssinanteDto>() : Result<AssinanteDto>.Success(pessoa.ToDto());
    }
}

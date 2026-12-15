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
/// Entrega o e-mail e o telefone da pessoa. A permissão na unidade é decidida antes de qualquer leitura do cadastro; sem
/// ela, a resposta é a de «não existe» e o desfecho fica registrado. A leitura permitida grava, com a identidade de quem
/// leu, um registro por pessoa lida, antes de a resposta sair (ADR-0153).
/// </summary>
public static class LerContatosDoAssinanteQueryHandler
{
    public static async Task<Result<ContatosDoAssinanteDto>> Handle(
        LerContatosDoAssinanteQuery query, IRepositorioDosAssinantes repositorio, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(verificador);
        DecisaoPermitida? permitida = await LeituraRegistradaDeAssinantes.PermitirAsync(query.UnidadeId, ResourceTiposConfiguracao.ContatosDeAssinante, verificador, cancellationToken).ConfigureAwait(false);
        return permitida is null
            ? LeituraRegistradaDeAssinantes.NaoEncontrado<ContatosDoAssinanteDto>()
            : await LerAsync(query, permitida, repositorio, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ContatosDoAssinanteDto>> LerAsync(
        LerContatosDoAssinanteQuery query, DecisaoPermitida permitida, IRepositorioDosAssinantes repositorio,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorIdNaUnidadeAsync(query.Id, query.UnidadeId, cancellationToken).ConfigureAwait(false);
        await LeituraRegistradaDeAssinantes.RegistrarAsync(
            permitida, ResourceTiposConfiguracao.ContatosDeAssinante, pessoa is null ? [] : [pessoa.Id], verificador, cancellationToken).ConfigureAwait(false);
        return pessoa is null ? LeituraRegistradaDeAssinantes.NaoEncontrado<ContatosDoAssinanteDto>() : Result<ContatosDoAssinanteDto>.Success(pessoa.ToContatosDto());
    }
}

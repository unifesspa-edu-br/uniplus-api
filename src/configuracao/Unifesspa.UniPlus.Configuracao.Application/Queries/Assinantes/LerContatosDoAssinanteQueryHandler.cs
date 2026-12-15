namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Assinantes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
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
        DecisaoDeAcesso decisao = await DecidirAsync(query.UnidadeId, verificador, cancellationToken).ConfigureAwait(false);
        if (decisao is not DecisaoPermitida permitida)
        {
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
            return Result<ContatosDoAssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado);
        }

        return await LerAsync(query, permitida, repositorio, verificador, cancellationToken).ConfigureAwait(false);
    }

    private static Task<DecisaoDeAcesso> DecidirAsync(Guid unidadeId, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        PermissionRequirement requisito = PermissaoConfiguracao.AssinantesManter.Requisito;
        ResourceContext resource = ResourceContext.From(
            ResourceTiposConfiguracao.ContatosDeAssinante, ClassificacaoDeProtecao.Pessoal, unidadeId).Value!;
        return verificador.AvaliarAsync(requisito, resource, cancellationToken);
    }

    private static async Task<Result<ContatosDoAssinanteDto>> LerAsync(
        LerContatosDoAssinanteQuery query, DecisaoPermitida permitida, IRepositorioDosAssinantes repositorio,
        IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        PessoaCadastradaParaAssinar? pessoa = await repositorio.ObterPorIdNaUnidadeAsync(query.Id, query.UnidadeId, cancellationToken).ConfigureAwait(false);
        if (pessoa is null)
        {
            await verificador.RegistrarDesfechoAsync([permitida], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
            return Result<ContatosDoAssinanteDto>.Failure(RecusasDoCadastroDeAssinantes.NaoEncontrado);
        }

        await verificador.RegistrarParaCadaAsync(permitida, ResourceTiposConfiguracao.ContatosDeAssinante, [pessoa.Id], cancellationToken: cancellationToken).ConfigureAwait(false);
        return Result<ContatosDoAssinanteDto>.Success(pessoa.ToContatosDto());
    }
}

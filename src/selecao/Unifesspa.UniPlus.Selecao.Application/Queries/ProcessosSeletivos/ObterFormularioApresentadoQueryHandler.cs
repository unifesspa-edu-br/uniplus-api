namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using DTOs;

using Services;

using Unifesspa.UniPlus.Kernel.Results;

/// <remarks>
/// <para>
/// Antes de projetar, confere a <c>SchemaVersion</c> contra as capacidades de leitura que
/// <see cref="IRegistroCodecsEnvelope"/> declara: sob o regime de codec único reescrito no lugar
/// (ADR-0175, ADR-0109 Emenda 2), uma versão que deixou de ser a corrente não ganha
/// decodificador próprio, e bytes que coincidentemente têm a forma atual não a tornam reconhecida.
/// </para>
/// </remarks>
public static class ObterFormularioApresentadoQueryHandler
{
    public static async Task<Result<FormularioApresentadoDoProcessoDto>> Handle(
        ObterFormularioApresentadoQuery query,
        IProcessoSeletivoRepository processoSeletivoRepository,

        IRegistroCodecsEnvelope registroCodecs,
        EnderecosDosDocumentosDoAto enderecos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);

        ArgumentNullException.ThrowIfNull(registroCodecs);
        ArgumentNullException.ThrowIfNull(enderecos);

        Result<VersaoConfiguracao> atual = await Services.VersaoAtualDoProcessoResolver
            .ResolverAsync(query.ProcessoSeletivoId, processoSeletivoRepository, cancellationToken)
            .ConfigureAwait(false);
        return atual.IsFailure
            ? Result<FormularioApresentadoDoProcessoDto>.Failure(atual.Error!)
            : await ProjetarDaVersaoAsync(query, atual.Value!, registroCodecs, enderecos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<FormularioApresentadoDoProcessoDto>> ProjetarDaVersaoAsync(
        ObterFormularioApresentadoQuery query,
        VersaoConfiguracao atual,
        IRegistroCodecsEnvelope registroCodecs,
        EnderecosDosDocumentosDoAto enderecos,
        CancellationToken cancellationToken)
    {
        // Código fora do formato não designa formulário nenhum: é o mesmo não encontrado do formulário ausente.
        if (CodigoDoFormulario.Criar(query.FormularioCodigo) is not { IsSuccess: true } codigo)
        {
            return NaoEncontrado();
        }

        DocumentosDoAtoNoAcervo acervo = await enderecos
            .DoAtoAsync(query.ProcessoSeletivoId, atual.AtoCriadorId, cancellationToken)
            .ConfigureAwait(false);
        return ComoLeituraPublica(
            ProjecaoDoFormularioDaVersao.Projetar(atual, codigo.Value!, registroCodecs, acervo));
    }

    private static Result<FormularioApresentadoDoProcessoDto> ComoLeituraPublica(
        Result<FormularioApresentadoDoProcessoDto?> projetado)
    {
        if (projetado.IsFailure)
        {
            return Result<FormularioApresentadoDoProcessoDto>.Failure(projetado.Error!);
        }

        return projetado.Value is { } formulario
            ? Result<FormularioApresentadoDoProcessoDto>.Success(formulario)
            : NaoEncontrado();
    }

    private static Result<FormularioApresentadoDoProcessoDto> NaoEncontrado() =>
        Result<FormularioApresentadoDoProcessoDto>.Failure(AcessoAoProcesso.NaoEncontrado());
}

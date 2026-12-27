namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide quem abre os arquivos do documento do resultado, que trazem nota, modalidade e motivo de cada inscrição, e registra a leitura.
/// Abrir exige consultar os dados identificadores e os dados sensíveis na unidade responsável pela fase.
/// </summary>
/// <remarks>Não confere a permissão de publicar os documentos da fase, que a rota já exigiu.</remarks>
public sealed class AcessoAosArquivosDoResultado(IVerificadorDeAcesso verificador)
{
    // Um arquivo pode ter milhares de inscrições.
    private const int InscricoesPorRegistro = 500;

    /// <summary>
    /// Se quem pergunta poderia abrir os arquivos, sem registrar acesso. Serve a mostrar o que a pessoa pode fazer; quem entrega um arquivo
    /// decide por <see cref="DecidirAsync"/>.
    /// </summary>
    internal async Task<bool> PodeAsync(UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken)
    {
        ResourceContext alvo = AcessoAoProcesso.ResourceDaFase(fase, processoId);
        return await TemAsync(PermissaoSelecao.DadosIdentificadoresConsultar, alvo, cancellationToken).ConfigureAwait(false)
            && await TemAsync(PermissaoSelecao.DadosSensiveisConsultar, alvo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Exige as duas permissões de consultar os dados e registra a negativa.</summary>
    /// <returns>A decisão dos dados sensíveis, com que a leitura é registrada; na falta de uma das duas, o processo não encontrado.</returns>
    internal async Task<Result<DecisaoPermitida>> DecidirAsync(UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken)
    {
        ResourceContext alvo = AcessoAoProcesso.ResourceDaFase(fase, processoId);
        Result<DecisaoPermitida> identificadores = await ExigirAsync(PermissaoSelecao.DadosIdentificadoresConsultar, alvo, cancellationToken).ConfigureAwait(false);
        return identificadores.IsFailure
            ? identificadores
            : await ExigirAsync(PermissaoSelecao.DadosSensiveisConsultar, alvo, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Registra a leitura dos dados de cada inscrição do arquivo.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">Uma das leituras não foi registrada, e o arquivo não pode ser aberto.</exception>
    internal async Task RegistrarLeituraAsync(DecisaoPermitida decisao, IReadOnlyList<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        foreach (Guid[] inscricoes in inscricaoIds.Distinct().Chunk(InscricoesPorRegistro))
        {
            await verificador.RegistrarParaCadaAsync(
                decisao, ResourceTiposSelecao.Inscricao, inscricoes, resourceEhInscricao: true, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<bool> TemAsync(PermissaoSelecao permissao, ResourceContext alvo, CancellationToken cancellationToken) =>
        await verificador.PodeAsync(permissao.Requisito, alvo, cancellationToken).ConfigureAwait(false) == ResultadoDoAcesso.Permitido;

    private async Task<Result<DecisaoPermitida>> ExigirAsync(PermissaoSelecao permissao, ResourceContext alvo, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso decisao = await verificador.AvaliarAsync(permissao.Requisito, alvo, cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida permitida) return Result<DecisaoPermitida>.Success(permitida);
        await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return Result<DecisaoPermitida>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(decisao.Resultado, AcessoAoProcesso.NaoEncontrado()));
    }
}

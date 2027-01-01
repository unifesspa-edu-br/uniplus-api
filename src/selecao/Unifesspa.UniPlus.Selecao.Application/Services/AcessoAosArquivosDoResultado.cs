namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide quem abre os arquivos do documento do resultado, que trazem nota, modalidade e motivo de cada inscrição, e registra a leitura.
/// Abrir exige publicar os documentos da fase e consultar os dados identificadores e os dados sensíveis na unidade responsável pela fase.
/// </summary>
/// <remarks>
/// A lista das três permissões é a única definição da regra da abertura. A consulta do resultado mostra se a conta pode abrir por
/// <see cref="PodeAbrirAsync"/>; quem entrega um arquivo decide por <see cref="DecidirAsync"/>, depois de a rota ter exigido a de publicar.
/// </remarks>
public sealed class AcessoAosArquivosDoResultado(IVerificadorDeAcesso verificador)
{
    // Um arquivo pode ter milhares de inscrições.
    private const int InscricoesPorRegistro = 500;

    private static readonly PermissaoSelecao[] PermissoesDeDados =
    [
        PermissaoSelecao.DadosIdentificadoresConsultar,
        PermissaoSelecao.DadosSensiveisConsultar,
    ];

    private static readonly PermissaoSelecao[] PermissoesDeAbertura = [PermissaoSelecao.DocumentosDaFasePublicar, .. PermissoesDeDados];

    /// <summary>
    /// Se quem pergunta poderia abrir os arquivos, sem registrar acesso. Serve a mostrar o que a pessoa pode fazer; quem entrega um arquivo
    /// decide por <see cref="DecidirAsync"/>.
    /// </summary>
    internal Task<bool> PodeAsync(UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken) =>
        PodeAsync(PermissoesDeDados, fase, processoId, cancellationToken);

    /// <summary>Se quem pergunta tem as três permissões da abertura na unidade da fase, sem registrar acesso.</summary>
    internal Task<bool> PodeAbrirAsync(UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken) =>
        PodeAsync(PermissoesDeAbertura, fase, processoId, cancellationToken);

    private async Task<bool> PodeAsync(
        PermissaoSelecao[] permissoes, UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken)
    {
        ResourceContext alvo = AcessoAoProcesso.ResourceDaFase(fase, processoId);
        foreach (PermissaoSelecao permissao in permissoes)
        {
            if (!await TemAsync(permissao, alvo, cancellationToken).ConfigureAwait(false)) return false;
        }
        return true;
    }

    /// <summary>Exige as permissões de dados da abertura e registra a negativa.</summary>
    /// <returns>A decisão dos dados sensíveis, com que a leitura é registrada; na falta de uma das duas, o processo não encontrado.</returns>
    internal async Task<Result<DecisaoPermitida>> DecidirAsync(UnidadeDaFase fase, Guid processoId, CancellationToken cancellationToken)
    {
        ResourceContext alvo = AcessoAoProcesso.ResourceDaFase(fase, processoId);
        Result<DecisaoPermitida> decisao = Result<DecisaoPermitida>.Failure(AcessoAoProcesso.NaoEncontrado());
        foreach (PermissaoSelecao permissao in PermissoesDeDados)
        {
            decisao = await ExigirAsync(permissao, alvo, cancellationToken).ConfigureAwait(false);
            if (decisao.IsFailure) return decisao;
        }
        return decisao;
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

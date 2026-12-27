namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Prepara a persistência e lê as evidências imutáveis de cada envio da inscrição e dos formulários das convocações dela, sem
/// confirmar a transação. As leituras da inscrição não enxergam o comprovante de convocação.
/// </summary>
public interface IComprovanteDaInscricaoRepository
{
    /// <summary>
    /// O comprovante que ocupa a posição <paramref name="numero"/> na ordem de emissão da inscrição (o instante, e o id para
    /// desempatar), com o total emitido. Só ele é lido e decifrado; <see langword="null"/> quando a posição não existe.
    /// </summary>
    Task<ComprovanteNaPosicao?> ObterComprovanteAsync(Guid inscricaoId, int numero, CancellationToken cancellationToken = default);

    /// <summary>
    /// O comprovante que ocupa a posição <paramref name="numero"/> na ordem de emissão do formulário na convocação, com o
    /// total emitido por ele nela. Só ele é lido e decifrado; <see langword="null"/> quando a posição não existe.
    /// </summary>
    Task<ComprovanteNaPosicao?> ObterComprovanteDaConvocacaoAsync(
        Guid inscricaoId, Guid convocacaoId, string formularioCodigo, int numero, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quantos comprovantes cada formulário emitiu em cada convocação da inscrição, sem carregar nem decifrar o conteúdo. O
    /// formulário que não foi enviado não consta.
    /// </summary>
    Task<IReadOnlyList<ComprovantesDoFormularioNaConvocacao>> ContarComprovantesDasConvocacoesAsync(
        Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quando cada inscrição emitiu cada comprovante, em ordem de emissão, lido só por projeção, sem carregar nem decifrar o
    /// conteúdo. A posição de cada emissão na sua inscrição é o número do comprovante.
    /// </summary>
    Task<IReadOnlyList<EmissaoDoComprovante>> ObterEmissoesAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default);

    /// <summary>
    /// O instante do primeiro envio de cada inscrição, o menor instante entre os comprovantes, lido só por projeção, sem
    /// carregar nem decifrar o conteúdo deles. A inscrição sem comprovante não consta.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, DateTimeOffset>> ObterPrimeirosEnviosAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default);

    /// <summary>Lê por projeção, sem decifrar, o comprovante mais recente; omite inscrições sem comprovante ou modalidade derivada.</summary>
    Task<IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao>> ObterModalidadesDoComprovanteMaisRecenteAsync(
        IReadOnlyCollection<Guid> inscricoes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Se cada inscrição tinha respondido sim ao dado no instante informado, pelo último comprovante emitido até ele, seja a
    /// resposta informada, seja a derivada. O comprovante posterior não conta, e a falta de resposta é não. O dado de número
    /// de documento ou de cifra individual não é lido aqui. Lê por projeção, sem decifrar, e omite a inscrição que não tinha
    /// comprovante.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, bool>> ObterRespostasSimNoInstanteAsync(
        IReadOnlyCollection<Guid> inscricoes, string dadoCodigo, DateTimeOffset instante, CancellationToken cancellationToken = default);

    /// <summary>O identificador do último comprovante emitido, sem ler nem decifrar as respostas; nulo quando a inscrição não foi enviada.</summary>
    Task<Guid?> ObterIdDoMaisRecenteAsync(Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os documentos que cada comprovante informado registrou, lidos por projeção, sem carregar nem decifrar as respostas. Ao
    /// contrário das leituras da inscrição, esta enxerga o comprovante de convocação. O comprovante de outra inscrição não vem.
    /// </summary>
    Task<IReadOnlyList<DocumentosDoComprovanteEmitido>> ListarDocumentosAsync(
        Guid inscricaoId, IReadOnlyCollection<Guid> comprovanteIds, CancellationToken cancellationToken = default);

    /// <summary>O comprovante da inscrição pelo identificador, com as respostas decifradas; nulo quando não é dela.</summary>
    Task<ComprovanteInscricao?> ObterPorIdAsync(Guid inscricaoId, Guid comprovanteId, CancellationToken cancellationToken = default);

    /// <summary>Todos os comprovantes da inscrição, sem decifrar os dados de cifra individual.</summary>
    Task<IReadOnlyList<ComprovanteInscricao>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>Grava o comprovante emitido, da inscrição ou de uma convocação — nunca pela navegação do agregado.</summary>
    Task AdicionarComprovanteAsync(ComprovanteInscricao comprovante, CancellationToken cancellationToken = default);
}

namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A que envio pertence cada documento de um formulário de convocação. O documento é da inscrição, e não da convocação: pertence
/// ao último envio aceito que o alterou e, enquanto nenhum envio o tiver aceitado, ao primeiro que for aceito.
/// </summary>
public static class DocumentosNoEnvioDaConvocacao
{
    /// <summary>
    /// Os documentos que passam ao envio: os que só estavam em rascunho de outra convocação, ainda que a exigência deles não se
    /// aplique, e os que este envio alterou. O de um envio anterior que este não alterou fica onde está.
    /// </summary>
    /// <param name="documentos">Os documentos do formulário, de qualquer convocação da inscrição.</param>
    /// <param name="preenchimentoDoEnvio">O preenchimento que se envia.</param>
    /// <param name="preenchimentosEnviados">Os preenchimentos do formulário já enviados em outras convocações.</param>
    /// <param name="alterados">Os documentos que este envio alterou.</param>
    public static IReadOnlySet<Guid> QuePassamAoEnvio(IEnumerable<ApresentacaoDeDocumento> documentos, Guid preenchimentoDoEnvio,
        IReadOnlySet<Guid> preenchimentosEnviados, IReadOnlySet<Guid> alterados)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(preenchimentosEnviados);
        ArgumentNullException.ThrowIfNull(alterados);

        return documentos
            .Where(d => d.PreenchimentoId != preenchimentoDoEnvio
                && (!preenchimentosEnviados.Contains(d.PreenchimentoId) || alterados.Contains(d.Id)))
            .Select(static d => d.Id).ToHashSet();
    }

    /// <summary>
    /// Os documentos que o envio altera ao aplicar a correção pendente: os que perdem arquivo marcado para sair e os que recebem
    /// arquivo aceito da mesma exigência e pessoa.
    /// </summary>
    /// <param name="documentos">Os documentos do formulário, de qualquer convocação da inscrição.</param>
    /// <param name="arquivos">Os arquivos da inscrição.</param>
    /// <param name="correcoes">As correções pendentes que o envio aplica.</param>
    /// <param name="emCorrecao">Os documentos dessas correções.</param>
    /// <param name="arquivosAceitos">Os arquivos que contam neste envio.</param>
    public static IReadOnlySet<Guid> AlteradosPelaCorrecao(
        IReadOnlyCollection<ApresentacaoDeDocumento> documentos, IReadOnlyCollection<ArquivoDaApresentacao> arquivos,
        CorrecoesDaInscricao correcoes, IEnumerable<ApresentacaoDaCorrecaoPendente> emCorrecao, IReadOnlySet<Guid> arquivosAceitos)
    {
        ArgumentNullException.ThrowIfNull(arquivos);
        ArgumentNullException.ThrowIfNull(correcoes);
        ArgumentNullException.ThrowIfNull(arquivosAceitos);
        HashSet<Guid> marcados = [.. correcoes.Todas.SelectMany(static c => c.ArquivosRetirados)];
        HashSet<Guid?> comRetirada = [.. arquivos.Where(a => marcados.Contains(a.Id)).Select(static a => a.ApresentacaoId)];
        HashSet<Guid?> comAceito = [.. arquivos.Where(a => arquivosAceitos.Contains(a.Id)).Select(static a => a.ApresentacaoDaCorrecaoPendenteId)];
        HashSet<(Guid, string?)> comAcrescimo = [.. emCorrecao.Where(d => comAceito.Contains(d.Id)).Select(Chave)];

        return documentos.Where(d => comRetirada.Contains(d.Id) || comAcrescimo.Contains(Chave(d)))
            .Select(static d => d.Id).ToHashSet();
    }

    /// <summary>
    /// Os arquivos que ainda não valem no primeiro envio, pendentes ou em verificação: ficam para o envio seguinte, mesmo que
    /// outra convocação os tenha iniciado.
    /// </summary>
    public static IReadOnlyList<ArquivoDaApresentacao> QueFicamParaOEnvioSeguinte(
        IReadOnlyCollection<ApresentacaoDeDocumento> documentos, IEnumerable<ArquivoDaApresentacao> arquivos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(arquivos);
        HashSet<Guid?> doFormulario = [.. documentos.Select(static d => d.Id)];

        return [.. arquivos.Where(a => a.ApresentacaoId is not null && doFormulario.Contains(a.ApresentacaoId)
            && a.Situacao is SituacaoDoArquivoDoCandidato.Pendente or SituacaoDoArquivoDoCandidato.EmVerificacao)];
    }

    private static (Guid ExigenciaId, string? MembroId) Chave(IDocumentoDaInscricao documento) => (documento.ExigenciaId, documento.MembroId);
}

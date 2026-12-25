namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Entities;

using Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

using ValueObjects;

/// <summary>
/// Compõe a seção de documentos do comprovante (UNI-REQ-0029) a partir da avaliação da inscrição e dos
/// arquivos confirmados: cada exigência da inscrição que se aplica, ou pode se aplicar, ao candidato,
/// com a consequência escrita por extenso enquanto a pessoa não enviou o que se pede. O item de um grupo de quantidade mínima que o candidato não
/// precisou enviar porque o grupo já está atendido sai como dispensada, e sem consequência: listá-la como
/// pendente, com a consequência de eliminação, contradiria a inscrição aceita.
/// </summary>
public static class DocumentosDoComprovante
{
    /// <summary>A situação do item que um grupo de quantidade mínima atendido dispensa.</summary>
    public const string SituacaoDispensada = "DISPENSADA";

    /// <summary>A situação do documento facultativo que a pessoa não enviou.</summary>
    public const string SituacaoNaoEnviada = "NAO_ENVIADO";

    public static IReadOnlyList<DocumentoDoComprovante> Compor(
        DocumentosDaInscricao documentos, IReadOnlyList<ArquivoConfirmado> arquivos,
        IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)>? semAceite = null)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        ArgumentNullException.ThrowIfNull(arquivos);
        semAceite ??= new HashSet<(Guid, string?)>();

        DocumentoAvaliado[] daInscricao = [.. documentos.DosFormulariosAvaliados.Where(static d => d.Situacao != SituacaoDoDocumento.NaoExigido)];

        return [.. daInscricao.Select(d => ComporItem(d, daInscricao, arquivos, semAceite))];
    }

    private static DocumentoDoComprovante ComporItem(
        DocumentoAvaliado avaliado, DocumentoAvaliado[] todos, IReadOnlyList<ArquivoConfirmado> arquivos,
        IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> semAceite)
    {
        bool semConsequencia = avaliado.DispensadoPeloGrupo || avaliado.Situacao == SituacaoDoDocumento.Satisfeita;
        DocumentoExigido exigencia = avaliado.Documento;
        IReadOnlyList<ArquivoDoComprovante> doItem = ArquivosDoItem(avaliado, arquivos);
        bool naoEnviado = doItem.Count == 0 && FacultativoNaoEnviado(avaliado, semAceite);
        return new DocumentoDoComprovante(
            exigencia.Id, exigencia.TipoDocumentoCodigo, exigencia.TipoDocumentoNome, exigencia.Obrigatorio,
            SituacaoDe(avaliado, naoEnviado), avaliado.OcorrenciaId,
            semConsequencia ? null : ConsequenciaDe(avaliado, todos), doItem);
    }

    private static string SituacaoDe(DocumentoAvaliado avaliado, bool naoEnviado)
    {
        if (avaliado.DispensadoPeloGrupo)
        {
            return SituacaoDispensada;
        }

        return naoEnviado ? SituacaoNaoEnviada : avaliado.Situacao.Codigo();
    }

    // Quem chama confere antes que o item não tem arquivo confirmado.
    private static bool FacultativoNaoEnviado(
        DocumentoAvaliado avaliado, IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> semAceite) =>
        !avaliado.Documento.Obrigatorio
        && avaliado.Situacao == SituacaoDoDocumento.Pendente
        && !avaliado.Grupos.Any(static g => g.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens)
        && !semAceite.Contains((avaliado.QueRecebeOArquivo.Id, avaliado.OcorrenciaId));

    private static IReadOnlyList<ArquivoDoComprovante> ArquivosDoItem(DocumentoAvaliado avaliado, IReadOnlyList<ArquivoConfirmado> arquivos) =>
        [.. arquivos.Where(a => a.ExigenciaId == avaliado.QueRecebeOArquivo.Id && string.Equals(a.OcorrenciaId, avaliado.OcorrenciaId, StringComparison.Ordinal))
            .OrderBy(static a => a.ConfirmadoEm).ThenBy(static a => a.ArquivoId)
            .Select(static a => new ArquivoDoComprovante(a.HashSha256, a.TamanhoBytes, a.Formato.Codigo()))];

    /// <summary>A consequência de não atender a exigência, em linguagem do candidato; nula sem consequência declarada.</summary>
    /// <param name="referencia">O que falta, no meio da frase, como "o documento RG".</param>
    public static string? ConsequenciaPorEscrito(string? consequenciaDoDescumprimento, string referencia, bool plural = false) => (CatalogoDe<ConsequenciaDoDescumprimento>.TentarObter(consequenciaDoDescumprimento, out ConsequenciaDoDescumprimento valor) ? valor : (ConsequenciaDoDescumprimento?)null) switch
    {
        ConsequenciaDoDescumprimento.EliminaDoProcesso => $"Sem {referencia}, você será eliminado do processo seletivo.",
        ConsequenciaDoDescumprimento.RetiraAModalidade => $"Sem {referencia}, você perderá a modalidade e continuará nas demais em que concorre.",
        ConsequenciaDoDescumprimento.RetiraOAcrescimo => $"Sem {referencia}, o acréscimo do Fator de Atenuação das Desigualdades de Acesso não será concedido.",
        ConsequenciaDoDescumprimento.SemEfeitoNoResultado => $"Sem {referencia}, ou se {(plural ? "eles não forem aceitos" : "ele não for aceito")}, o seu resultado no processo seletivo não muda.",
        _ => null,
    };

    /// <summary>
    /// O grupo de quantidade mínima é a unidade da consequência (UNI-REQ-0070): dentro dele, vale a do grupo mais
    /// externo, escrita sobre os documentos do grupo, e as alternativas só orientam o que falta — a
    /// consequência própria delas não vale, e o grupo sem consequência não tem texto. Fora de um grupo de
    /// quantidade mínima, vale a da própria exigência; o grupo que exige todos os itens não carrega consequência.
    /// </summary>
    private static string? ConsequenciaDe(DocumentoAvaliado avaliado, IReadOnlyList<DocumentoAvaliado> todos)
    {
        GrupoDeComprovacao? grupo = avaliado.Grupos.FirstOrDefault(static g => g.Forma == FormaDeComprovacao.QuantidadeMinimaDeItens);
        if (grupo is null)
        {
            return ConsequenciaPorEscrito(avaliado.Documento.ConsequenciaDoDescumprimento?.Codigo(), $"o documento {avaliado.Documento.TipoDocumentoNome}");
        }

        string nomes = string.Join(", ", NoGrupo(grupo, todos).Select(static d => d.Documento.TipoDocumentoNome).Distinct(StringComparer.Ordinal));
        return ConsequenciaPorEscrito(grupo.ConsequenciaDoDescumprimento, $"os documentos exigidos ({nomes})", plural: true);
    }

    private static IEnumerable<DocumentoAvaliado> NoGrupo(GrupoDeComprovacao grupo, IReadOnlyList<DocumentoAvaliado> todos) =>
        todos.Where(d => d.Grupos.Any(g => g.GrupoId == grupo.GrupoId));
}

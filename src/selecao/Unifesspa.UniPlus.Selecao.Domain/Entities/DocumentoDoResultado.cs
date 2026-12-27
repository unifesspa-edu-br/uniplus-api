namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O documento do resultado de um item do edital, pedido por uma pessoa e gerado pelo sistema a partir de um cálculo da classificação ou de
/// uma chamada. Fica em geração até terminar pronto, com falha ou descartado; outra emissão torna o pronto substituído.
/// Em cada lista só um documento vale: o que está em geração ou pronto.
/// </summary>
public sealed class DocumentoDoResultado : EntityBase
{
    private readonly List<ArquivoDoResultado> _arquivos = [];
    private readonly List<AssinanteDoResultado> _assinantes = [];

    public Guid ProcessoSeletivoId { get; private init; }
    public string ItemDoEdital { get; private init; } = null!;
    public int CicloDoItem { get; private init; }
    /// <summary>Preenchido só no documento que sai de um cálculo.</summary>
    public Guid? CalculoId { get; private init; }

    /// <summary>Preenchido só no documento que sai de uma chamada.</summary>
    public Guid? ChamadaId { get; private init; }

    /// <summary>A versão publicada da configuração de onde saiu a lista de assinantes: as posições só têm sentido dentro dela.</summary>
    public Guid VersaoConfiguracaoId { get; private init; }

    public OrigemDoDocumento Origem => CalculoId is { } calculo ? new CalculoDeOrigem(calculo) : new ChamadaDeOrigem(ChamadaId!.Value);

    /// <summary>A versão do que o documento mostra, a da origem no momento do pedido.</summary>
    public int VersaoDoModelo { get; private init; }

    /// <summary>O SHA-256 dos dados de que o documento depende: quando eles mudam, é preciso gerar outro.</summary>
    public string ResumoDosDados { get; private init; } = null!;

    /// <summary>A situação gravada; <see cref="SituacaoEm"/> também considera o prazo da geração.</summary>
    public SituacaoDoDocumentoDoResultado Situacao { get; private set; }

    /// <summary>Preenchida só quando a geração falhou.</summary>
    public FalhaNaGeracaoDoDocumento? Falha { get; private set; }

    public DateTimeOffset PedidoEm { get; private init; }

    /// <summary>A partir deste instante, a geração que não terminou é considerada falha.</summary>
    public DateTimeOffset PrazoAte { get; private init; }

    /// <summary>Preenchida só quando o documento ficou pronto.</summary>
    public DateTimeOffset? GeradoEm { get; private set; }

    public string PedidoPorConta { get; private init; } = null!;
    public string? PedidoPorNome { get; private init; }

    /// <summary>O PDF do documento que recebe assinatura; nulo quando o arquivo não é do documento ou é a planilha.</summary>
    public ArquivoDoResultado? PdfQueRecebeAssinatura(Guid arquivoId) =>
        _arquivos.SingleOrDefault(arquivo => arquivo.Id == arquivoId && arquivo.Formato == FormatoDeDocumento.Pdf);

    /// <summary>Os arquivos na ordem de publicação, por anexo, formato e parte; permanecem após o encerramento do documento pronto.</summary>
    public IReadOnlyList<ArquivoDoResultado> Arquivos =>
        [.. _arquivos.OrderBy(static arquivo => arquivo.Anexo).ThenBy(static arquivo => arquivo.Formato).ThenBy(static arquivo => arquivo.Parte)];

    /// <summary>Todas as posições da lista de assinantes da fase no momento do pedido, na ordem, inclusive as de quem ficou de fora.</summary>
    public IReadOnlyList<AssinanteDoResultado> Assinantes => [.. _assinantes.OrderBy(static assinante => assinante.Posicao)];

    // Construtor de materialização do EF Core.
    private DocumentoDoResultado()
    {
    }

    /// <summary>Registra o pedido de geração, que nasce em geração.</summary>
    /// <param name="item">O processo, o item e o ciclo do resultado.</param>
    /// <param name="versaoConfiguracaoId">A versão publicada de onde saiu a lista de assinantes.</param>
    /// <param name="resumo">O SHA-256, em hexadecimal minúsculo, dos dados de que o documento depende.</param>
    /// <param name="assinantes">A lista da fase, conferida no instante do pedido.</param>
    /// <exception cref="ArgumentException">Falta dado do pedido, o resumo não é um SHA-256 ou o prazo não é posterior ao pedido.</exception>
    public static DocumentoDoResultado Pedir(
        OcorrenciaDoItemDoEdital item, OrigemDoDocumento origem, Guid versaoConfiguracaoId, string resumo, AutoriaDoRegistro autoria,
        DateTimeOffset prazoAte, AssinantesDaEmissao assinantes)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(origem);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(assinantes);
        DocumentoDoResultado documento = new(item, origem, ResumoSha256.De(resumo), autoria, prazoAte) { VersaoConfiguracaoId = versaoConfiguracaoId };
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(documento.PrazoAte, documento.PedidoEm, nameof(prazoAte));
        documento._assinantes.AddRange(assinantes.Posicoes.Select(posicao => AssinanteDoResultado.Registrar(documento, posicao)));
        return documento;
    }

    /// <summary>Quem assina o documento, na ordem da lista da fase e com os dados gravados no pedido, nunca com os do cadastro atual.</summary>
    public IReadOnlyList<AssinanteApto> AssinantesAptos() => [.. Assinantes.Select(static assinante => assinante.Apto()).OfType<AssinanteApto>()];

    /// <summary>A lista de assinantes gravada no pedido, inclusive as posições de quem ficou de fora, para montar os arquivos.</summary>
    public AssinantesDaEmissao AssinantesGravados() => AssinantesDaEmissao.Criar(Assinantes.Select(static assinante => assinante.NaEmissao()));

    private DocumentoDoResultado(
        OcorrenciaDoItemDoEdital item, OrigemDoDocumento origem, ResumoSha256 resumo, AutoriaDoRegistro autoria, DateTimeOffset prazoAte)
    {
        (ProcessoSeletivoId, ItemDoEdital, CicloDoItem) = (item.ProcessoSeletivoId, item.ItemDoEdital, item.CicloDoItem);
        (CalculoId, ChamadaId) = ReferenciasDa(origem);
        (ResumoDosDados, VersaoDoModelo) = (resumo.Valor, origem.VersaoAtualDoModelo);
        (PedidoPorConta, PedidoPorNome) = (autoria.RegistradoPor, autoria.RegistradoPorNome);
        (PedidoEm, PrazoAte) = (autoria.RegistradoEm.TruncadoEmMicrossegundos(), prazoAte.TruncadoEmMicrossegundos());
        Situacao = SituacaoDoDocumentoDoResultado.EmGeracao;
    }

    private static (Guid? CalculoId, Guid? ChamadaId) ReferenciasDa(OrigemDoDocumento origem) => origem switch
    {
        CalculoDeOrigem { CalculoId: var calculo } when calculo != Guid.Empty => (calculo, null),
        ChamadaDeOrigem { ChamadaId: var chamada } when chamada != Guid.Empty => (null, chamada),
        _ => throw new ArgumentOutOfRangeException(nameof(origem), origem, "Falta o identificador da origem."),
    };

    /// <summary>Em que pé está a geração no instante: a que passou do prazo sem terminar é falha, mesmo que ninguém a tenha gravado.</summary>
    public SituacaoDoDocumentoDoResultado SituacaoEm(DateTimeOffset instante) =>
        Situacao == SituacaoDoDocumentoDoResultado.EmGeracao && instante >= PrazoAte ? SituacaoDoDocumentoDoResultado.Falhou : Situacao;

    /// <summary>Por que a geração falhou, no instante; nula fora da falha. A que passou do prazo sem terminar falhou por tempo esgotado.</summary>
    public FalhaNaGeracaoDoDocumento? FalhaEm(DateTimeOffset instante) =>
        SituacaoEm(instante) == SituacaoDoDocumentoDoResultado.Falhou ? Falha ?? FalhaNaGeracaoDoDocumento.TempoEsgotado : null;

    /// <summary>
    /// Se o documento responde a um novo pedido com a origem e os dados informados: está em geração no prazo ou pronto e saiu dos mesmos.
    /// </summary>
    public bool Atende(OrigemDoDocumento origem, string resumoDosDados, DateTimeOffset instante) =>
        SituacaoEm(instante) is SituacaoDoDocumentoDoResultado.EmGeracao or SituacaoDoDocumentoDoResultado.Pronto
        && Origem == origem
        && ResumoDosDados == resumoDosDados;

    /// <summary>
    /// Deixa de ser o documento que vale: o pronto fica substituído, a geração em andamento é descartada e a atrasada falha.
    /// </summary>
    /// <returns>Falso, sem mudar nada, quando o documento já não valia.</returns>
    public bool EncerrarPorNovaEmissao(DateTimeOffset instante)
    {
        if (Situacao == SituacaoDoDocumentoDoResultado.Pronto)
        {
            Situacao = SituacaoDoDocumentoDoResultado.Substituido;
            return true;
        }

        return SituacaoEm(instante) == SituacaoDoDocumentoDoResultado.Falhou
            ? Falhar(FalhaNaGeracaoDoDocumento.TempoEsgotado)
            : Descartar();
    }

    /// <summary>Termina a geração com todos os arquivos dos anexos da origem, em cada formato exigido.</summary>
    /// <returns>Falso, sem mudar nada, quando a geração já terminou ou passou do prazo; a que passou do prazo ainda pode registrar a falha.</returns>
    /// <exception cref="ArgumentException">Falta ou sobra anexo ou formato, falta ou se repete parte, o mesmo arquivo aparece duas vezes ou há arquivo que não pode entrar no documento.</exception>
    public bool Concluir(IReadOnlyList<ArquivoGerado> arquivos, DateTimeOffset geradoEm)
    {
        ArgumentNullException.ThrowIfNull(arquivos);
        if (SituacaoEm(geradoEm) != SituacaoDoDocumentoDoResultado.EmGeracao)
            return false;
        ExigirAnexosInteiros(Origem.Anexos, arquivos);
        _arquivos.AddRange([.. arquivos.Select(arquivo => ArquivoDoResultado.Registrar(this, arquivo))]);
        (Situacao, GeradoEm) = (SituacaoDoDocumentoDoResultado.Pronto, geradoEm.TruncadoEmMicrossegundos());
        return true;
    }

    /// <summary>Termina a geração sem arquivos, com o motivo da falha.</summary>
    /// <returns>Falso, sem mudar nada, quando a geração já terminou.</returns>
    public bool Falhar(FalhaNaGeracaoDoDocumento falha)
    {
        if (!Enum.IsDefined(falha))
            throw new ArgumentOutOfRangeException(nameof(falha), falha, "Falha desconhecida.");
        if (Situacao != SituacaoDoDocumentoDoResultado.EmGeracao)
            return false;
        (Situacao, Falha) = (SituacaoDoDocumentoDoResultado.Falhou, falha);
        return true;
    }

    /// <summary>Termina a geração sem arquivos, porque os dados mudaram enquanto ela acontecia.</summary>
    /// <returns>Falso, sem mudar nada, quando a geração já terminou.</returns>
    public bool Descartar()
    {
        if (Situacao != SituacaoDoDocumentoDoResultado.EmGeracao)
            return false;
        Situacao = SituacaoDoDocumentoDoResultado.Descartado;
        return true;
    }

    // Um documento sem um dos anexos, ou com parte a menos, seria publicado como se estivesse inteiro.
    private static void ExigirAnexosInteiros(IReadOnlyList<AnexoDoResultado> anexos, IReadOnlyList<ArquivoGerado> arquivos)
    {
        var exigidos = anexos.SelectMany(static anexo => FormatosDoDocumento.Exigidos.Select(formato => (anexo, formato))).ToHashSet();
        var recebidos = arquivos.GroupBy(static arquivo => (anexo: arquivo.Anexo, formato: arquivo.Documento.Formato)).ToList();
        if (!exigidos.SetEquals(recebidos.Select(static grupo => grupo.Key)) || !recebidos.All(static grupo => TemTodasAsPartes(grupo)))
            throw new ArgumentException("O documento precisa de todas as partes de cada anexo, uma vez cada, em cada formato.", nameof(arquivos));
        if (arquivos.DistinctBy(static arquivo => arquivo.Documento.Id).Count() != arquivos.Count)
            throw new ArgumentException("O mesmo arquivo não pode entrar duas vezes no documento.", nameof(arquivos));
    }

    private static bool TemTodasAsPartes(IEnumerable<ArquivoGerado> doGrupo)
    {
        ArquivoGerado[] arquivos = [.. doGrupo];
        return arquivos.All(arquivo => arquivo.Total == arquivos.Length)
            && arquivos.Select(static arquivo => arquivo.Parte).Order().SequenceEqual(Enumerable.Range(1, arquivos.Length));
    }
}

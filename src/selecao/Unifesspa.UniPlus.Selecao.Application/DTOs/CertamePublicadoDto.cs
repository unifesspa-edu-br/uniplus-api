namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Domain.Enums;
using Domain.Interfaces;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

/// <summary>Papel registrado de uma publicação divulgada.</summary>
public sealed record PapelDoAtoCertameDto(Guid AtoId, CodigoComRotulo<PapelDaPublicacaoPrevista>? Papel);

/// <summary>
/// Par código/nome de um item de catálogo congelado na publicação — serve tanto ao tipo do
/// processo quanto ao tipo de uma etapa.
/// </summary>
/// <remarks>
/// Nome deliberadamente genérico: um schema chamado "tipo de processo" referenciado pelo campo
/// <c>tipoEtapa</c> diria ao integrador que o tipo de uma etapa é um tipo de processo.
/// </remarks>
public sealed record TipoCatalogadoCertameDto(string Codigo, string Nome);

/// <summary>
/// Período de inscrição e o identificador legível do edital. O número é opcional: nem toda
/// publicação o declara.
/// </summary>
public sealed record PeriodoInscricaoCertameDto(string? Numero, DateTimeOffset Inicio, DateTimeOffset Fim);

/// <summary>Município e fuso institucional congelados na publicação.</summary>
public sealed record LocalidadeCertameDto(string CodigoIbge, string Nome, string Uf, FusoHorarioDto FusoHorario);

/// <summary>
/// Taxa de inscrição. <see langword="null"/> no lugar deste bloco quando a publicação não
/// configurou taxa — a ausência é estado válido, não erro.
/// </summary>
public sealed record TaxaInscricaoCertameDto(bool Cobra, string? Valor, IReadOnlyList<CodigoComRotulo<FundamentoIsencao>> Fundamentos);

/// <summary>
/// O documento do edital: o identificador do documento, o seu resumo criptográfico e o endereço de
/// onde baixá-lo.
/// </summary>
/// <param name="UrlDownload">
/// Endereço do arquivo no acervo público (ADR-0132): permanente, de leitura anônima e nunca
/// pré-assinado. É do ato que publicou a versão, e continua servindo o mesmo arquivo depois de uma
/// retificação. Nulo enquanto a cópia para o acervo não terminou, então o endereço nunca aponta para arquivo
/// ausente; a resposta muda de <c>ETag</c> quando o endereço chega.
/// </param>
public sealed record DocumentoEditalCertameDto(Guid DocumentoEditalId, string HashSha256, Uri? UrlDownload);

/// <summary>
/// Um documento de um ato no acervo público: o edital ou um anexo dele. É a forma que o contrato
/// público usa para todo documento de ato, e a que os atos avulsos reaproveitam.
/// </summary>
/// <param name="Papel"><c>principal</c> para o documento que é o próprio ato, <c>anexo</c> para o que o acompanha.</param>
/// <param name="Nome">Nome com que o arquivo é salvo por quem o baixa.</param>
/// <param name="TipoDeMidia">Tipo de mídia do arquivo.</param>
/// <param name="TamanhoBytes">Tamanho do arquivo, em bytes.</param>
/// <param name="HashSha256">Hash SHA-256 do arquivo em hexadecimal minúsculo, o que o ato atestou.</param>
/// <param name="UrlDownload">
/// Endereço permanente e de leitura anônima, como o de <see cref="DocumentoEditalCertameDto"/>. Nunca é nulo: o documento do ato
/// só entra na lista de documentos depois da cópia ao acervo.
/// </param>
public sealed record DocumentoDoAtoCertameDto(
    string Papel,
    string Nome,
    string TipoDeMidia,
    long TamanhoBytes,
    string HashSha256,
    [property: Description("Endereço permanente e de leitura anônima. Nunca é nulo: o documento do ato só entra na lista de documentos depois da cópia ao acervo, e por isso o endereço dele já existe.")]
    Uri UrlDownload);

/// <summary>
/// O edital de uma versão já divulgada do certame: o ato que a criou, o endereço do arquivo no
/// acervo público e os documentos dele.
/// </summary>
/// <param name="AtoId">O ato normativo que criou a versão — a chave que a linha do tempo de publicações já tem.</param>
/// <param name="UrlDownload">
/// Endereço permanente e de leitura anônima, como o de <see cref="DocumentoEditalCertameDto"/>; nulo enquanto a cópia
/// ao acervo não terminou.
/// </param>
/// <param name="Documentos">
/// O edital como documento principal e os anexos em seguida, na ordem em que o edital os apresenta.
/// Vazia enquanto a cópia ao acervo não terminou.
/// </param>
public sealed record EditalPublicadoCertameDto(
    Guid AtoId,
    Uri? UrlDownload,
    [property: Description("O edital como documento principal e os anexos em seguida. O documento do ato só entra na lista depois da cópia ao acervo; antes disso a lista é vazia e urlDownload do edital é nulo.")]
    IReadOnlyList<DocumentoDoAtoCertameDto> Documentos)
{
    [Description("Correção direta desta publicação; nula quando não corrigida.")]
    public CorrecaoDaPublicacaoDto? CorrigidaPor { get; init; }

    [Description("Publicação em novo ciclo que substituiu esta publicação; nula quando não substituída. Nunca é errata.")]
    public SubstituicaoDaPublicacaoDto? SubstituidaPor { get; init; }
}

/// <summary>
/// Presente só quando o edital foi emendado: informa ao candidato que houve retificação e por quê.
/// </summary>
public sealed record RetificacaoCertameDto(Guid AtoRetificadoId, string Motivo);

/// <summary>A unidade que administra o certame, e onde ela fica.</summary>
public sealed record UnidadeAdministradoraCertameDto(
    string Sigla,
    string Nome,
    string Tipo,
    string? CidadeNome,
    string? CidadeUf);

/// <summary>Uma etapa do processo, como o edital a comunica.</summary>
/// <remarks>
/// Sem bancas, sem regras de recurso e sem produtos: bancas e produtos são maquinário de execução
/// interna, e a regra de recurso viaja no envelope como referência ao catálogo de regras, com
/// código, versão e resumo criptográfico — publicá-la exporia o modelo interno de regras a um
/// consumidor anônimo sem lhe dizer nada que o edital já não diga em prosa.
/// </remarks>
public sealed record EtapaCertameDto(
    string Nome,
    CodigoComRotulo<CaraterEtapa> Carater,
    TipoCatalogadoCertameDto TipoEtapa,
    string? Peso,
    string? NotaMinima,
    int? Ordem,
    string? FaseCodigo,
    DateTimeOffset? Inicio,
    DateTimeOffset? Fim);

/// <summary>Quantas vagas cada modalidade recebe numa oferta de curso.</summary>
public sealed record VagaPorModalidadeCertameDto(string ModalidadeCodigo, int Quantidade);

/// <summary>
/// Uma oferta de curso do certame, com o que a nomeia para o candidato — curso, grau, unidade
/// ofertante e turnos —, como estava na definição da distribuição de vagas publicada.
/// </summary>
public sealed record OfertaDeCursoCertameDto(
    Guid OfertaCursoOrigemId,
    string CursoNome,
    string CursoGrau,
    string UnidadeOfertanteNome,
    string CidadeDoLocalDeOferta,
    string RegimeDeTurno,
    IReadOnlyList<string> Turnos)
{
    private static readonly Dictionary<string, string> Rotulos = new(StringComparer.Ordinal)
    {
        ["MATUTINO"] = "Matutino",
        ["VESPERTINO"] = "Vespertino",
        ["NOTURNO"] = "Noturno",
        ["INTEGRAL"] = "Integral",
    };

    public static OfertaDeCursoCertameDto DaCopia(Guid ofertaCursoOrigemId, CopiaDaOfertaDeCurso copia)
    {
        ArgumentNullException.ThrowIfNull(copia);
        return new(ofertaCursoOrigemId, copia.CursoNome, copia.CursoGrau, copia.UnidadeOfertanteNome,
            copia.CidadeDoLocalDeOferta, copia.RegimeDeTurno, copia.Turnos);
    }

    internal static string RotuloDoTurno(string turno) => Rotulos.GetValueOrDefault(turno, turno);

    [ObrigatorioNoContrato]
    public string Nome
    {
        get
        {
            string turnos = string.Join(" e ", Turnos.Select(static turno => Rotulos.GetValueOrDefault(turno, turno)));
            string periodo = RegimeDeTurno == "INTEGRAL" ? $"{Rotulos[RegimeDeTurno]} ({turnos})" : turnos;
            return $"{CursoNome} ({CursoGrau}) — {UnidadeOfertanteNome} — {CidadeDoLocalDeOferta} — {periodo}";
        }
    }
}

/// <summary>
/// Quantas opções de curso a inscrição admite neste certame — uma ou duas. É regra do edital: o
/// candidato lê quantos cursos pode declarar antes de se inscrever.
/// </summary>
public sealed record OpcoesDeCursoCertameDto(int Numero);

/// <summary>
/// O quadro de vagas de uma oferta de curso.
/// </summary>
/// <remarks>
/// Só o quadro e o total de vagas do edital. A conferência da reserva legal e as vagas retiradas no
/// ajuste são o rastro aritmético de como o total foi alcançado, e pertencem à auditoria da
/// distribuição, não ao que o edital comunica.
/// </remarks>
public sealed record QuadroDeVagasCertameDto(
    Guid OfertaCursoOrigemId,
    IReadOnlyList<VagaPorModalidadeCertameDto> Quadro,
    int TotalDeVagasDoEdital);

/// <summary>Uma fase do cronograma, com o período que o candidato precisa observar.</summary>
public sealed record FaseCronogramaCertameDto(
    int Ordem,
    string Codigo,
    DateTimeOffset? Inicio,
    DateTimeOffset? Fim,
    bool ColetaInscricao,
    bool ColetaSolicitacaoIsencao,
    bool PermitePedidoDeReenvio);

/// <summary>Formatos de arquivo aceitos numa exigência documental.</summary>
/// <remarks>
/// <see cref="Qualquer"/> verdadeiro e <see cref="Lista"/> nula são a mesma afirmação vista de dois
/// ângulos — o envelope os congela em bicondicional, e a projeção preserva a forma.
/// </remarks>
public sealed record FormatosAceitosCertameDto(bool Qualquer, IReadOnlyList<CodigoComRotulo<FormatoPermitido>>? Lista);

/// <summary>
/// Uma exigência documental, reduzida ao que o candidato precisa saber para reunir os documentos.
/// </summary>
/// <remarks>
/// Rótulo, aplicabilidade, obrigatoriedade, formatos aceitos, prazo de emissão e validade, e nada mais. O que motiva
/// juridicamente cada exigência, a condição que a dispara, a fase em que ela incide e os metadados
/// dos dados que a condicionam ficam fora: a página do certame não explica o requisito legal de
/// cada exigência.
/// <para>
/// <see cref="Aplicabilidade"/> acompanha <see cref="Obrigatorio"/> porque sozinha a
/// obrigatoriedade mente: uma exigência condicional incide apenas sobre quem satisfaz o gatilho, e
/// publicá-la como obrigatória faria o candidato de ampla concorrência reunir documento que não lhe
/// é pedido.
/// </para>
/// </remarks>
public sealed record ExigenciaDocumentalCertameDto(
    string Rotulo,
    CodigoComRotulo<Aplicabilidade> Aplicabilidade,
    bool Obrigatorio,
    FormatosAceitosCertameDto Formatos,
    PrazoDeEmissaoCertameDto? PrazoDeEmissao,
    ValidadeDoDocumentoCertameDto? Validade,
    ModeloDocumentalCertameDto? Modelo);

/// <summary>Modelo documental congelado na publicação.</summary>
public sealed record ModeloDocumentalCertameDto(string Nome, IReadOnlyList<ArquivoDoModeloCertameDto> Arquivos);

/// <summary>Arquivo disponível para download no acervo público.</summary>
public sealed record ArquivoDoModeloCertameDto(CodigoComRotulo<FormatoDoArquivoDoModelo> Formato, long TamanhoBytes, Uri UrlDownload);

/// <summary>Uma condição de atendimento especializado ofertada no certame.</summary>
public sealed record CondicaoAtendimentoCertameDto(string Codigo, string Nome);

/// <summary>
/// O atendimento especializado ofertado: as condições que o candidato pode declarar, os recursos
/// disponíveis e os tipos de deficiência contemplados.
/// </summary>
public sealed record AtendimentoCertameDto(
    IReadOnlyList<CondicaoAtendimentoCertameDto> Condicoes,
    IReadOnlyList<string> Recursos,
    IReadOnlyList<CondicaoAtendimentoCertameDto> TiposDeficiencia);

/// <summary>
/// O certame como o cidadão o vê — projetado campo a campo da configuração congelada, nunca por
/// recorte de subárvore do documento: é a forma declarada que impede um bloco novo do domínio de
/// atravessar a fronteira pública por omissão.
/// </summary>
/// <remarks>
/// <see cref="AtoCriadorId"/> é o ato normativo que criou a versão servida. Ele acompanha a
/// resposta porque quem compõe a página do certame precisa casá-lo com a linha do tempo de
/// publicações — sem isso, "a linha do tempo está completa" e "a linha do tempo está atrasada"
/// seriam indistinguíveis para o consumidor.
/// <para>
/// <see cref="IdentificadorLegivel"/> é o endereço público do certame, lido da configuração
/// congelada — nunca do cadastro vivo: o endereço de um certame publicado não muda quando o cadastro
/// muda, e é por ele que a página pública e o acervo localizam o certame.
/// </para>
/// <para>
/// <see cref="Nome"/> é o título do certame no instante da publicação. Ele não vive na configuração
/// congelada — é atributo do processo —, e congelá-lo aqui é o que impede a página pública de
/// exibir um título editado depois, sob uma retificação que ainda não tem publicidade.
/// </para>
/// <para>
/// <see cref="VersaoProjecao"/> e <see cref="HashConfiguracao"/> são o selo do conteúdo, e viajam
/// no corpo porque quem compõe a página precisa deles para montar o próprio selo. O hash sozinho
/// não basta: ele identifica o ENVELOPE congelado, e acrescentar um campo a esta projeção não o
/// altera — um cache endereçado só por ele continuaria servindo a resposta anterior depois do
/// deploy. A versão da projeção é o que separa as duas.
/// </para>
/// <para>
/// <see cref="Situacao"/> é a única parte da resposta que não vem da projeção: depende do instante
/// da leitura, e por isso é calculada a cada consulta e nunca guardada no documento divulgado.
/// </para>
/// <para>
/// <see cref="EditaisPublicados"/> é a outra parte que a leitura acrescenta: os documentos de cada ato
/// divulgado do processo, que cresce a cada retificação e a cada ato que não cria versão e por isso não
/// pertence ao documento da versão vigente.
/// </para>
/// </remarks>
public sealed record CertamePublicadoDto(
    Guid ProcessoSeletivoId,
    string IdentificadorLegivel,
    Guid AtoCriadorId,
    string Nome,
    string VersaoProjecao,
    string HashConfiguracao,
    TipoCatalogadoCertameDto TipoProcesso,
    PeriodoInscricaoCertameDto Periodo,
    LocalidadeCertameDto Localidade,
    UnidadeAdministradoraCertameDto UnidadeAdministradora,
    DocumentoEditalCertameDto DocumentoEdital,
    IReadOnlyList<OfertaDeCursoCertameDto> Ofertas,
    OpcoesDeCursoCertameDto OpcoesDeCurso,
    IReadOnlyList<string> ModalidadesOfertadas,
    IReadOnlyList<QuadroDeVagasCertameDto> Vagas,
    IReadOnlyList<EtapaCertameDto> Etapas,
    CodigoComRotulo<OrigemCandidatos> OrigemCandidatos,
    IReadOnlyList<FaseCronogramaCertameDto> CronogramaFases,
    IReadOnlyList<ExigenciaDocumentalCertameDto> DocumentosExigidos,
    AtendimentoCertameDto Atendimento,
    TaxaInscricaoCertameDto? TaxaInscricao,
    RetificacaoCertameDto? Retificacao)
{
    [JsonRequired]
    public ProvaPresencialCertameDto ProvaPresencial { get; init; } = new(false, []);

    /// <summary>
    /// Situação do período de inscrição no instante da leitura, pela mesma regra da vitrine.
    /// </summary>
    /// <remarks>
    /// Fica fora do construtor e é omitida quando nula: o documento divulgado é gravado sem ela, e a
    /// leitura a acrescenta. Na resposta da consulta ela está sempre presente.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CodigoComRotulo<SituacaoDoCertame>? Situacao { get; init; }

    /// <summary>
    /// Os documentos de cada ato divulgado do processo: o edital de cada versão, da mais antiga à mais
    /// recente, seguido dos atos que não criam versão. O de <see cref="DocumentoEdital"/> é o da versão
    /// vigente e também consta aqui.
    /// </summary>
    /// <remarks>
    /// Mesma forma de <see cref="Situacao"/>: fora do construtor e omitida quando nula, para que o
    /// documento já divulgado, gravado sem ela, continue legível. Na resposta da consulta ela está
    /// sempre presente — vazia quando nenhum edital foi registrado ainda.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EditalPublicadoCertameDto>? EditaisPublicados { get; init; }

    /// <summary>Papéis por ato divulgado, independentes dos documentos.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PapelDoAtoCertameDto>? PapeisPorAto { get; init; }
}

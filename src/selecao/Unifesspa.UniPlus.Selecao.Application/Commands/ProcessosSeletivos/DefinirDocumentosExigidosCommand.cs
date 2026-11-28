namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using System.ComponentModel;
using System.Text.Json;

using Domain.Enums;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// Entrada de uma condição do gatilho DNF, usada por <see cref="AplicabilidadeDaExigenciaInput"/>.
/// <see cref="Operador"/>/<see cref="Valor"/> seguem o mesmo formato de <c>CondicaoPrecondicaoInput</c>
/// (códigos declarados em <see cref="Regras.Enums.Operador"/>; <see cref="Valor"/> é texto,
/// interpretado como JSON quando possível). A cláusula ausente é recusada; a cláusula negativa é recusada pelo domínio.
/// </summary>
public sealed record CondicaoGatilhoInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] int? Clausula,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Fato,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][AceitaCodigosDe<Operador>] string? Operador,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Valor)
{
    /// <summary>O caminho do dado do candidato da condição, dentro dela, no pedido.</summary>
    public const string CaminhoDoFato = "fato";

    /// <summary>O caminho do valor comparado pela condição, dentro dela, no pedido.</summary>
    public const string CaminhoDoValor = "valor";
}

/// <summary>
/// Entrada de uma base legal (ADR-0074), usada por <see cref="IndeferimentoDoDocumentoInput"/> e por
/// <see cref="IndeferimentoDoGrupoInput"/>. <see cref="Abrangencia"/>/<see cref="Status"/>
/// são códigos canônicos (<see cref="TipoAbrangencia"/>/
/// <see cref="StatusBaseLegal"/>). A validação para prosseguir (≥1
/// RESOLVIDO por exigência que determina resultado) é da publicação, não deste PUT —
/// aqui só a forma de cada item é validada. No pedido, use os códigos de abrangência e situação lidos no GET.
/// </summary>
public sealed record BaseLegalInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] string? Referencia,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<TipoAbrangencia>]
    string? Abrangencia,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")]
    [property: AceitaCodigosDe<StatusBaseLegal>]
    string? Situacao,
    string? Observacao = null)
{
    /// <summary>O caminho da lista de bases legais no pedido, igual na exigência de documento e no grupo.</summary>
    public const string CaminhoDaLista = "indeferimento.basesLegais";
}

/// <summary>O tipo de documento do catálogo que a exigência pede; o handler lê dele só a identidade.</summary>
/// <param name="Id">Identidade do tipo de documento no catálogo.</param>
public sealed record TipoDocumentoDaExigenciaInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] Guid? Id);

/// <summary>
/// O momento em que o documento é coletado: a fase, a etapa dela quando a fase se subdivide e o formulário.
/// </summary>
/// <param name="FaseId">Fase do cronograma que exige o documento; obrigatória, e a raiz confere que ela é do processo.</param>
/// <param name="EtapaId">
/// Etapa dessa fase em que o documento é coletado; ausente, o documento é da fase inteira. A raiz confere
/// que a etapa é do processo e acontece naquela fase.
/// </param>
/// <param name="FormularioCodigo">
/// Código do formulário do processo a que o documento pertence: obrigatório em toda exigência, e um dos
/// formulários que a fase responde. É ele que diz em qual formulário o candidato apresenta o documento,
/// porque dois formulários podem dividir a fase.
/// </param>
public sealed record MomentoDaExigenciaInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] Guid? FaseId,
    Guid? EtapaId = null,
    [property: ObrigatorioNoContrato] string? FormularioCodigo = null)
{
    /// <summary>O caminho do código do formulário no pedido.</summary>
    public const string CaminhoDoFormulario = ConferenciaDasExigenciasDoFormulario.CaminhoDoFormulario;
}

/// <summary>
/// A quem a exigência se aplica: <c>GERAL</c> ou <c>CONDICIONAL</c>. A lista de condições vazia ou ausente é
/// coerente com <c>GERAL</c> e com <c>CONDICIONAL</c> "exigida de ninguém".
/// </summary>
/// <param name="Tipo">Código <c>GERAL</c> ou <c>CONDICIONAL</c>, lido no GET; ausente, o domínio recusa a exigência.</param>
/// <param name="Condicoes">As condições do gatilho, em forma normal disjuntiva.</param>
public sealed record AplicabilidadeDaExigenciaInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<Aplicabilidade>] string? Tipo, IReadOnlyList<CondicaoGatilhoInput>? Condicoes = null)
{
    /// <summary>O caminho do tipo da aplicabilidade no pedido.</summary>
    public const string CaminhoDoTipo = "aplicabilidade.tipo";

    /// <summary>O caminho da lista de condições no pedido.</summary>
    public const string CaminhoDasCondicoes = "aplicabilidade.condicoes";
}

/// <summary>O que acontece quando o documento não é apresentado, e a base legal da obrigação.</summary>
/// <param name="Obrigatorio">Se a falta do documento impede a inscrição de seguir; ausente é recusado pelo domínio.</param>
/// <param name="ConsequenciaDoDescumprimento">Código da consequência do descumprimento, lido no GET; ausente, a exigência não determina resultado.</param>
/// <param name="BasesLegais">As bases legais da exigência; ausentes valem lista vazia, válida na escrita e pendente na publicação quando exigida.</param>
/// <param name="AbrePrazoParaReenvio">Se o indeferimento abre prazo para o candidato reenviar o documento; ausente é recusado pelo domínio.</param>
public sealed record IndeferimentoDoDocumentoInput([property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] bool? Obrigatorio, [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] bool? AbrePrazoParaReenvio, [property: AceitaCodigosDe<ConsequenciaDoDescumprimento>] string? ConsequenciaDoDescumprimento = null, IReadOnlyList<BaseLegalInput>? BasesLegais = null)
{
    /// <summary>O caminho da consequência no pedido.</summary>
    public const string CaminhoDaConsequencia = "indeferimento.consequenciaDoDescumprimento";

    /// <summary>O caminho da obrigatoriedade no pedido.</summary>
    public const string CaminhoDoObrigatorio = "indeferimento.obrigatorio";

    /// <summary>O caminho da escolha de abrir prazo para reenvio no pedido.</summary>
    public const string CaminhoDoPrazoParaReenvio = "indeferimento.abrePrazoParaReenvio";
}

/// <summary>O modelo de documento que a exigência oferece ao candidato; o handler lê dele só a identidade.</summary>
/// <param name="ModeloId">Identidade do modelo, que precisa ser deste processo. Obrigatório quando o modelo é citado.</param>
public sealed record ModeloDaExigenciaInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    Guid? ModeloId);

/// <summary>
/// O que restringe o arquivo que o candidato envia: formatos, tamanho, prazo de emissão, validade e modelo.
/// </summary>
/// <param name="FormatosPermitidos">
/// Valor JSON polimórfico: a string <c>"QUALQUER"</c> ou um array de itens, cada um um texto ou um objeto
/// <c>{formato, tamanhoMaximoBytesMax}</c>. Ausente (propriedade ausente ou <c>null</c>) é recusado com
/// <c>FormatosPermitidos.Obrigatorio</c>; presente em forma inválida, com <c>FormatosPermitidos.FormaInvalida</c>.
/// </param>
/// <param name="TamanhoMaximoBytes">Tamanho máximo do arquivo, em bytes, quando presente.</param>
/// <param name="PrazoDeEmissao">
/// Prazo de emissão do documento; omitido, a escolha é apagada e a publicação a recusa como pendente.
/// </param>
/// <param name="Validade">
/// Validade do documento; omitida, a escolha é apagada e a publicação a recusa como pendente.
/// </param>
/// <param name="Modelo">Modelo que a exigência oferece; ausente, a exigência não tem modelo.</param>
public sealed record RequisitosDoDocumentoInput(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422). Código do formato permitido; devolva só o código de cada formato lido no GET. Informe QUALQUER ou uma lista de códigos ou objetos com formato e tamanhoMaximoBytesMax.")]
    JsonElement? FormatosPermitidos,
    int? TamanhoMaximoBytes = null,
    PrazoDeEmissaoInput? PrazoDeEmissao = null,
    ValidadeDoDocumentoInput? Validade = null,
    ModeloDaExigenciaInput? Modelo = null)
{
    /// <summary>O caminho do tamanho máximo no pedido.</summary>
    public const string CaminhoDoTamanhoMaximo = "requisitos.tamanhoMaximoBytes";
}

/// <summary>
/// Entrada de uma exigência documental, usada por <see cref="RegraDeComprovacaoInformada"/>. O handler resolve o tipo
/// de documento contra o módulo Configuração e congela os atributos vigentes por valor (ADR-0061): o cliente
/// não os declara.
/// </summary>
/// <param name="TipoDocumento">O tipo de documento exigido.</param>
/// <param name="Momento">Quando e em qual formulário o documento é coletado.</param>
/// <param name="Aplicabilidade">A quem a exigência se aplica e sob qual gatilho.</param>
/// <param name="Indeferimento">A obrigatoriedade, a consequência do indeferimento e as bases legais.</param>
/// <param name="Requisitos">O que restringe o arquivo enviado.</param>
/// <param name="Chave">A chave devolvida pela leitura identifica a exigência a preservar.</param>
/// <param name="FatosComprovados">
/// Códigos dos fatos do próprio processo que o documento comprova; só eles contam para conferir a proteção do
/// tipo de documento, e o fato que apenas aciona a exigência pelo gatilho não entra. A publicação recusa a
/// exigência que ficar menos protegida que o fato mais protegido entre os comprovados.
/// </param>
public sealed record ItemDocumentoExigidoInput(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] TipoDocumentoDaExigenciaInput? TipoDocumento,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] MomentoDaExigenciaInput? Momento,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] AplicabilidadeDaExigenciaInput? Aplicabilidade,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] IndeferimentoDoDocumentoInput? Indeferimento,
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")] RequisitosDoDocumentoInput? Requisitos,
    IReadOnlyList<string>? FatosComprovados = null,
    string? Chave = null)
{
    /// <summary>O caminho da lista de dados do candidato que o documento comprova no pedido.</summary>
    public const string CaminhoDosFatosComprovados = "fatosComprovados";
}

/// <summary>
/// Como as apresentações da mesma exigência se distinguem, na forma do <see cref="DistincaoDasApresentacoes"/>
/// do domínio: <c>COMPETENCIA_MENSAL</c>/<c>EXERCICIO_ANUAL</c> (calendário derivável, exige
/// <see cref="DataReferencia"/>) ou <c>OCORRENCIA</c> (<see cref="OcorrenciasEsperadas"/> opcional).
/// </summary>
/// <param name="CriterioDeDistincao">Código do critério de distinção lido no GET (<see cref="Domain.Enums.CriterioDeDistincaoDasApresentacoes"/>).</param>
/// <param name="DataReferencia">Data a partir da qual o calendário é derivado.</param>
/// <param name="OcorrenciasEsperadas">Identificadores das ocorrências esperadas.</param>
public sealed record DistincaoDasApresentacoesInput([property: AceitaCodigosDe<CriterioDeDistincaoDasApresentacoes>] string? CriterioDeDistincao = null, DateOnly? DataReferencia = null, IReadOnlyList<string>? OcorrenciasEsperadas = null)
{
    /// <summary>O caminho da distinção no pedido.</summary>
    public const string Caminho = "cardinalidade.distincao";
}

/// <summary>
/// Quantas apresentações a exigência pede. A quantidade conta APRESENTAÇÕES, não arquivos; a distinção é
/// exclusiva da regra de documento. Ausente, a contagem não exige identificação específica.
/// </summary>
/// <param name="QuantidadeMinima">Quantidade mínima de apresentações; ausente vale 1 no domínio.</param>
/// <param name="Distincao">Como as apresentações se distinguem entre si.</param>
public sealed record CardinalidadeQualificadaInput(int? QuantidadeMinima = null, DistincaoDasApresentacoesInput? Distincao = null);

/// <summary>A consequência do indeferimento de um grupo com quantidade mínima de itens e as bases legais dela.</summary>
/// <param name="ConsequenciaDoDescumprimento">Código da consequência lido no GET; só o grupo com quantidade mínima de itens a declara.</param>
/// <param name="BasesLegais">As bases legais, só quando a consequência está declarada.</param>
public sealed record IndeferimentoDoGrupoInput([property: AceitaCodigosDe<ConsequenciaDoDescumprimento>] string? ConsequenciaDoDescumprimento = null, IReadOnlyList<BaseLegalInput>? BasesLegais = null, bool? AbrePrazoParaReenvio = null);

/// <summary>Regra informada para comprovar uma exigência documental.</summary>
public sealed record RegraDeComprovacaoInformada(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente ou nulo é recusado (422).")][property: AceitaCodigosDe<FormaDeComprovacao>] string? Forma,
    ItemDocumentoExigidoInput? Documento = null,
    CardinalidadeQualificadaInput? Cardinalidade = null,
    IndeferimentoDoGrupoInput? Indeferimento = null,
    IReadOnlyList<RegraDeComprovacaoInformada>? Itens = null,
    string? GrupoDoFormularioParaRepeticao = null);

/// <summary>
/// Substitui integralmente as regras de comprovação documental do processo.
/// </summary>
public sealed record DefinirDocumentosExigidosCommand(
    Guid ProcessoSeletivoId,
    IReadOnlyList<RegraDeComprovacaoInformada> RegrasDeComprovacao) : ICommand<Result>;

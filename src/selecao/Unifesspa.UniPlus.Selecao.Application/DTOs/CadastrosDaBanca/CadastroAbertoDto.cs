namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um cadastro aberto para análise: o que a lista mostra dele e o que a banca usa para decidir.</summary>
/// <param name="AvaliacaoId">O identificador do cadastro na banca.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="Nome">O nome de exibição da pessoa candidata, o social quando ela o prefere; ausente quando a inscrição não tem nome.</param>
/// <param name="Modalidade">A modalidade em que a pessoa candidata foi convocada.</param>
/// <param name="Chamada">A chamada da convocação.</param>
/// <param name="Situacao">O código da situação do cadastro.</param>
/// <param name="AtribuidaAMim">Se o cadastro está com quem consulta.</param>
/// <param name="AtribuidaA">Com quem o cadastro está; ausente quando ninguém está com ele.</param>
/// <param name="ETag">A versão do cadastro lido, a informar no <c>If-Match</c> do registro. Vai no cabeçalho <c>ETag</c>, e não no corpo.</param>
/// <param name="MotivosDeDecisao">Os motivos que o edital da chamada dá à banca, por tipo e código.</param>
/// <param name="ItensDeConferencia">Os itens a conferir neste cadastro, na ordem do edital da chamada.</param>
public sealed record CadastroAbertoDto(
    Guid AvaliacaoId,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    ModalidadeDoCadastroDto Modalidade,
    ChamadaDoCadastroDto Chamada,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string Situacao,
    bool AtribuidaAMim,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AvaliadorDoCadastroDto? AtribuidaA,
    [property: JsonIgnore] string ETag)
{
    /// <summary>Se o cadastro está reservado a quem concluiu a pré-análise; ausente quando a banca decide por votação, em que ninguém assume o cadastro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Reservado { get; init; } = false;

    /// <summary>Se a reserva é de quem consulta; ausente quando a banca decide por votação, em que ninguém assume o cadastro.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ReservadoAMim { get; init; } = false;

    /// <summary>A quem o cadastro está reservado; ausente quando ele não está reservado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AvaliadorDoCadastroDto>? ReservadoA { get; init; }

    // A impressão padrão do registro levaria o nome aos logs.
    public override string ToString() => nameof(CadastroAbertoDto);

    /// <summary>O nome civil da pessoa candidata; ausente quando não foi informado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NomeCivil { get; init; }

    /// <summary>O nome social da pessoa candidata; ausente quando ela não o usa ou não o informou.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NomeSocial { get; init; }

    /// <summary>O CPF completo da pessoa candidata, como «999.999.999-99»; só aparece na análise documental e na pré-análise documental.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Cpf { get; init; }

    /// <summary>
    /// Se quem consulta pode pedir o CPF completo da pessoa candidata pela rota de revelação; ausente quando a banca já recebe o CPF no
    /// cadastro. Serve para oferecer o pedido: quem decide é a revelação.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PodeRevelarCpf { get; init; }

    public required IReadOnlyList<MotivoParaDecidirDto> MotivosDeDecisao { get; init; }

    public required IReadOnlyList<ItemAConferirDto> ItensDeConferencia { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ParecerVigenteDto? ParecerVigente { get; init; }

    /// <summary>
    /// A devolução ainda sem resposta: na análise, a última, ausente quando há parecer vigente; na pré-análise, só para quem está com o
    /// cadastro, até a nova conclusão. Ausente quando não há.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UltimaDevolucaoDto? UltimaDevolucao { get; init; }

    /// <summary>As marcações salvas antes do registro, só para quem está com o cadastro; ausente quando não há.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RascunhoDaConferenciaDto? RascunhoDaConferencia { get; init; }

    /// <summary>Presente só na banca de pré-análise.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PreAnaliseDoCadastroDto? PreAnalise { get; init; }

    /// <summary>
    /// O parecer preliminar que a própria banca de pré-análise registrou ou, na análise, o da pré-análise que o edital liga a ela; ausente
    /// quando não há. O de outra pré-análise da convocação não aparece.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ParecerPreliminarEntregueDto>? PareceresPreliminares { get; init; }

    /// <summary>Os documentos que a banca analisa ou só confere, entregues ou não: os da pessoa candidata e os das pessoas da família, na ordem do edital.</summary>
    public required IReadOnlyList<ItemDoCadastroDto> Itens { get; init; }

    /// <summary>O envio mais recente de um formulário desta convocação; ausente quando nenhum foi enviado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? EnviadoEm { get; init; }

    /// <summary>
    /// O que a pessoa candidata declarou e a etapa da banca analisa, por formulário e seção: os dados que dizem quem passa pela etapa e os
    /// que fazem valer a exigência de um documento que a banca abre. O que a etapa não analisa não aparece nem é indicado; vazio quando não
    /// há dado a mostrar.
    /// </summary>
    public required IReadOnlyList<SecaoDeclaradaDto> DadosDeclarados { get; init; }

    /// <summary>
    /// Os dados calculados pelo sistema que a etapa da banca analisa, como a renda e a idade, por pessoa: primeiro a candidata, depois as da
    /// família na ordem em que foram informadas. Só aparece o dado que diz quem passa pela etapa ou que faz valer a exigência de um documento
    /// que a banca abre, com o valor usado nessa avaliação; o dado de que ele é calculado não aparece por causa dele. Vazio quando não há
    /// dado a mostrar.
    /// </summary>
    public required IReadOnlyList<DadosCalculadosDaPessoaDto> DadosCalculados { get; init; }

    /// <summary>
    /// Os documentos que deixaram de ser pedidos por causa de uma resposta do formulário, uma linha por pessoa e pergunta: primeiro as
    /// respostas de sim ou não. O que não é pedido só por outro motivo, como a modalidade ou a idade, não aparece. Só vem na análise
    /// documental e na conferência dos reenviados; vazia quando nenhuma resposta dispensou documento e ausente enquanto não se sabe se a
    /// pessoa passa pela etapa.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RespostaQueDispensouDto>? RespostasQueDispensaram { get; init; }

    /// <summary>
    /// O que impede agora quem consulta de registrar o parecer, com os códigos e as mensagens que o registro daria; vazia quando
    /// nada impede e ausente no cadastro decidido por votação, em que a consulta da votação responde. Serve para avisar antes: quem
    /// decide é o registro.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ImpedimentoDoParecerDto>? ImpedimentosDoParecer { get; init; }

    /// <summary>Se nada impede agora o registro do parecer; ausente no cadastro decidido por votação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PodeRegistrarParecer => ImpedimentosDoParecer is null ? null : ImpedimentosDoParecer.Count == 0;

    /// <summary>
    /// O que impede agora quem conduz a banca de devolver o cadastro para nova análise, com os códigos e as mensagens que a devolução
    /// daria; vazia quando nada impede e ausente para quem não conduz a banca. Serve para avisar antes: quem decide é a devolução.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<ImpedimentoDoAtoDto>? ImpedimentosDaDevolucao { get; init; }

    /// <summary>Se nada impede agora a devolução do cadastro; ausente para quem não conduz a banca.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? PodeDevolver => ImpedimentosDaDevolucao is null ? null : ImpedimentosDaDevolucao.Count == 0;
}

/// <param name="Codigo">O código da recusa.</param>
/// <param name="Mensagem">O texto da recusa.</param>
/// <param name="ItemId">O documento a que a recusa se refere; ausente quando ela é do cadastro inteiro.</param>
public sealed record ImpedimentoDoParecerDto(
    string Codigo, string Mensagem, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? ItemId = null);

/// <summary>Por que um ato sobre o cadastro seria recusado agora.</summary>
/// <param name="Codigo">O código da recusa.</param>
/// <param name="Mensagem">O texto da recusa.</param>
public sealed record ImpedimentoDoAtoDto(string Codigo, string Mensagem);

/// <param name="MotivoDeDecisaoId">O identificador que o parecer recebe para citar o motivo.</param>
/// <param name="Tipo">O tipo da decisão que o motivo fundamenta.</param>
/// <param name="Codigo">O código do motivo.</param>
/// <param name="Descricao">O texto do motivo no edital.</param>
/// <param name="Sentido">Se o motivo é favorável ou desfavorável à pessoa candidata.</param>
public sealed record MotivoParaDecidirDto(Guid MotivoDeDecisaoId, CodigoComRotulo<TipoMotivoDeDecisao> Tipo, string Codigo,
    string Descricao, CodigoComRotulo<SentidoDoMotivo> Sentido);

/// <param name="Chave">A chave do item na lista da banca.</param>
/// <param name="Texto">O que conferir.</param>
public sealed record ItemAConferirDto(string Chave, string Texto)
{
    /// <summary>
    /// A resposta do último parecer registrado por quem está com o cadastro. No cadastro devolvido, continua a aparecer só para essa
    /// pessoa, que corrige a partir dela. Ausente quando o item não foi marcado, quando ainda não há parecer e depois que o cadastro é
    /// redistribuído, mesmo que volte à pessoa anterior: quem o recebe marca do começo.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [AceitaCodigosDe<RespostaDaConferencia>]
    public string? Resposta { get; init; }

    /// <summary>Quando a resposta salva foi marcada; ausente no item sem marcação salva.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? MarcadaEm { get; init; }

    /// <summary>Presente quando a pessoa convocada enviou de novo depois da marcação salva.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool AnteriorAoReenvio { get; init; }
}

/// <summary>O rascunho das marcações.</summary>
/// <param name="VersaoDasMarcacoes">A versão a informar na próxima gravação e no registro.</param>
/// <param name="GravadoEm">Quando foi gravado pela última vez.</param>
public sealed record RascunhoDaConferenciaDto(string VersaoDasMarcacoes, DateTimeOffset GravadoEm)
{
    /// <summary>Só na pré-análise: os pedidos ainda não entregues sobre o que quem lê pode ver.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PedidoDoRascunhoDto>? Pedidos { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ParecerPreliminarDoRascunhoDto? ParecerPreliminar { get; init; }
}

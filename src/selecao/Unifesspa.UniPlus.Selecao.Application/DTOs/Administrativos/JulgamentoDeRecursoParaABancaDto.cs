namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um julgamento de recurso para quem o julga. Não traz CPF, texto do recurso nem documentos, e não diz quem votou nem o
/// sentido do voto de outra pessoa.
/// </summary>
/// <param name="Id">O identificador do julgamento.</param>
/// <param name="NumeroInscricao">O número da inscrição de quem recorreu.</param>
/// <param name="Nome">O nome de exibição de quem recorreu, o social quando a pessoa o prefere; ausente quando a inscrição não tem nome.</param>
/// <param name="AnaliseContestada">A análise contestada e a chamada dela.</param>
/// <param name="Decisao">A decisão contestada.</param>
/// <param name="EncaminhadoEm">Quando o julgamento foi encaminhado à banca.</param>
/// <param name="FimDoPrazoDeRecurso">O fim do prazo de recurso; com vários recursos no julgamento, o que termina por último.</param>
/// <param name="Situacao">Se o julgamento aguarda o fim do prazo, está pronto para a banca ou já foi decidido.</param>
/// <param name="Proposta">A proposta registrada, em votação ou já votada; nula enquanto não há proposta.</param>
/// <param name="MinhaParticipacao">O que a pessoa que consulta fez e pode fazer.</param>
/// <param name="Votacao">
/// Quantos votos a votação da proposta pede e já tem e, depois de encerrada, o placar; nula enquanto não há proposta e onde uma
/// só pessoa decide.
/// </param>
/// <param name="DecididoPorUmaPessoa">
/// Se uma só pessoa decide o recurso, sem votação: não há voto nem encerramento, e a proposta se decide direto.
/// </param>
/// <param name="MotivosAceitos">Os motivos do edital com que este julgamento pode ser decidido.</param>
/// <param name="Atribuicao">Com quem está o recurso onde uma só pessoa decide; nulo onde a banca vota.</param>
public sealed record JulgamentoDeRecursoParaABancaDto(
    Guid Id,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome,
    AnaliseContestadaDto AnaliseContestada,
    DecisaoContestadaDto Decisao,
    DateTimeOffset EncaminhadoEm,
    DateTimeOffset FimDoPrazoDeRecurso,
    CodigoComRotulo<SituacaoDoJulgamento> Situacao,
    PropostaDoJulgamentoDto? Proposta,
    ParticipacaoNoJulgamentoDto MinhaParticipacao,
    VotacaoNoJulgamentoDto? Votacao,
    bool DecididoPorUmaPessoa,
    IReadOnlyList<MotivoAceitoNoJulgamentoDto> MotivosAceitos,
    AtribuicaoNoJulgamentoDto? Atribuicao)
{
    /// <summary>As edições que aceitam notas nesta proposta.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EdicaoQueAceitaNotaDto>? EdicoesDoEnemQueAceitamNota { get; init; }

    /// <summary>O impedimento atual para propor notas.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ImpedimentoDoAtoDto? ImpedimentoDasNotas { get; init; }

    /// <summary>A decisão do recurso.</summary>
    [Description("A decisão do recurso; nula enquanto ele não é decidido.")]
    public DecisaoDoRecursoDto? DecisaoDoRecurso { get; init; }

    /// <summary>A devolução de proposta mais recente.</summary>
    [Description("A devolução de proposta mais recente; nula quando nenhuma proposta foi devolvida.")]
    public DevolucaoDaPropostaNoJulgamentoDto? UltimaDevolucao { get; init; }

    // A impressão padrão do registro levaria o número e o nome aos logs.
    public override string ToString() => nameof(JulgamentoDeRecursoParaABancaDto);
}

/// <summary>Uma edição indicada e as áreas necessárias para propor notas.</summary>
public sealed record EdicaoQueAceitaNotaDto(string Codigo, bool ExigeAsCincoAreas);

/// <summary>Com quem está o recurso, sem dizer o nome da outra pessoa.</summary>
public sealed record AtribuicaoNoJulgamentoDto(
    [property: Description("A atribuição que vale, informada ao passar o recurso a alguém; nula quando ele está livre.")] Guid? Id,
    CodigoComRotulo<SituacaoDaAtribuicaoDoRecurso> Situacao,
    [property: Description("Se quem consulta pode, agora, assumir o recurso.")] bool PodeAssumir);

/// <summary>A proposta que a banca vota ou que uma só pessoa decide.</summary>
public sealed record PropostaDoJulgamentoDto(
    Guid Id,
    [property: Description("A posição da proposta entre as do julgamento, a partir de 1.")] int Numero,
    DateTimeOffset RegistradaEm,
    [property: Description("Se a proposta melhora o resultado que a pessoa contestou.")] bool Melhora)
{
    /// <summary>As notas informadas na proposta.</summary>
    public IReadOnlyList<NotaDaPropostaDto> Notas { get; init; } = [];

    public override string ToString() => nameof(PropostaDoJulgamentoDto);
}

/// <summary>Uma nota informada na proposta.</summary>
public sealed record NotaDaPropostaDto(string EdicaoCodigo, string AreaCodigo, decimal Nota, CodigoComRotulo<SituacaoDaProvaNoEnem> Situacao)
{
    public override string ToString() => nameof(NotaDaPropostaDto);
}

/// <summary>A participação de quem consulta.</summary>
public sealed record ParticipacaoNoJulgamentoDto(
    [property: Description("A função por que a pessoa vota ou votou; nula quando ela não tem lugar com voto.")] CodigoComRotulo<FuncaoNaBanca>? Funcao,
    [property: Description("O voto que ela deu na proposta atual; nulo quando não votou.")] CodigoComRotulo<SentidoDoMotivo>? Voto,
    [property: Description("Se ela pode, agora, votar ou mudar o próprio voto.")] bool PodeVotar,
    [property: Description("Se ela pode registrar a proposta, devolvê-la e decidir; na banca que vota, também encerra a votação. "
        + "Onde uma só pessoa decide, só quando o recurso está com ela.")] bool Conduz,
    [property: Description("Se, pelo que a consulta informa, ela pode encerrar a votação. O pedido de encerramento ainda pode "
        + "ser recusado.")] bool PodeEncerrar)
{
    /// <summary>Por que a votação não pode ser encerrada agora.</summary>
    [Description("Por que a votação não pode ser encerrada agora; vazio quando nada o impede, e nulo para quem não conduz e "
        + "onde não há votação.")]
    public IReadOnlyList<ImpedimentoDoAtoDto>? ImpedimentosDoEncerramento { get; init; }
}

/// <summary>Os números da votação da proposta, sem dizer quem votou.</summary>
public sealed record VotacaoNoJulgamentoDto(
    [property: Description("O quórum da regra que rege o julgamento.")] int VotosNecessarios,
    int VotosRegistrados,
    [property: Description("Quantos votos faltam para o quórum; zero quando ele já foi atingido.")] int Faltam,
    [property: Description("Se o voto de todos os titulares encerra a votação.")] bool EncerraSozinha,
    [property: Description("O resultado e a contagem; nulo enquanto a votação está aberta.")] PlacarDoJulgamentoDto? Placar)
{
    /// <summary>Como a banca resolve o empate, quando declarado no edital.</summary>
    [Description("Como a banca resolve o empate; nulo quando o edital não declara desempate.")]
    public CodigoComRotulo<DesempateDaVotacao>? Desempate { get; init; }
}

/// <summary>O resultado de uma votação encerrada.</summary>
public sealed record PlacarDoJulgamentoDto(CodigoComRotulo<SentidoDoMotivo> Sentido, int Favoraveis, int Desfavoraveis);

/// <summary>Um motivo com que o julgamento pode ser decidido.</summary>
public sealed record MotivoAceitoNoJulgamentoDto(Guid Id, string Nome, CodigoComRotulo<SentidoDoMotivo> Sentido);

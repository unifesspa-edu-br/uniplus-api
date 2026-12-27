namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um julgamento de recurso para quem o julga. Não traz nome, CPF, número da inscrição, texto do recurso nem documentos, e não
/// diz quem votou nem o sentido do voto de outra pessoa.
/// </summary>
/// <param name="Id">O identificador do julgamento.</param>
/// <param name="Decisao">A decisão contestada.</param>
/// <param name="EncaminhadoEm">Quando o julgamento foi encaminhado à banca.</param>
/// <param name="FimDoPrazoDeRecurso">O fim do prazo de recurso; com vários recursos no julgamento, o que termina por último.</param>
/// <param name="Situacao">Se o julgamento aguarda o fim do prazo, está pronto para a banca ou já foi decidido.</param>
/// <param name="Proposta">A proposta registrada, em votação ou já votada; nula enquanto não há proposta.</param>
/// <param name="MinhaParticipacao">O que a pessoa que consulta fez e pode fazer.</param>
/// <param name="Votos">
/// Os votos registrados e os que faltam, por função da banca; vazio enquanto não há proposta e onde uma só pessoa decide.
/// </param>
/// <param name="DecididoPorUmaPessoa">
/// Se uma só pessoa decide o recurso, sem votação: não há voto nem encerramento, e a proposta se decide direto.
/// </param>
/// <param name="MotivosAceitos">Os motivos do edital com que este julgamento pode ser decidido.</param>
/// <param name="Atribuicao">Com quem está o recurso onde uma só pessoa decide; nulo onde a banca vota.</param>
public sealed record JulgamentoDeRecursoParaABancaDto(
    Guid Id,
    DecisaoContestadaDto Decisao,
    DateTimeOffset EncaminhadoEm,
    DateTimeOffset FimDoPrazoDeRecurso,
    CodigoComRotulo<SituacaoDoJulgamento> Situacao,
    PropostaDoJulgamentoDto? Proposta,
    ParticipacaoNoJulgamentoDto MinhaParticipacao,
    IReadOnlyList<VotosDaFuncaoDto> Votos,
    bool DecididoPorUmaPessoa,
    IReadOnlyList<MotivoAceitoNoJulgamentoDto> MotivosAceitos,
    AtribuicaoNoJulgamentoDto? Atribuicao);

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
    [property: Description("Se a proposta melhora o resultado que a pessoa contestou.")] bool Melhora,
    [property: Description("O sentido que venceu a votação; nulo enquanto ela não foi encerrada e onde uma só pessoa decide.")] CodigoComRotulo<SentidoDoMotivo>? SentidoApurado);

/// <summary>A participação de quem consulta.</summary>
public sealed record ParticipacaoNoJulgamentoDto(
    [property: Description("A função por que a pessoa vota ou votou; nula quando ela não tem lugar com voto.")] CodigoComRotulo<FuncaoNaBanca>? Funcao,
    [property: Description("O voto que ela deu na proposta atual; nulo quando não votou.")] CodigoComRotulo<SentidoDoMotivo>? Voto,
    [property: Description("Se ela pode, agora, votar ou mudar o próprio voto.")] bool PodeVotar,
    [property: Description("Se ela pode registrar a proposta, devolvê-la e decidir; na banca que vota, também encerra a votação. "
        + "Onde uma só pessoa decide, só quando o recurso está com ela.")] bool Conduz);

/// <summary>Os votos de uma função da banca, sem dizer de quem são nem o sentido deles.</summary>
public sealed record VotosDaFuncaoDto(
    CodigoComRotulo<FuncaoNaBanca> Funcao,
    int Registrados,
    [property: Description("Quantos lugares da função ainda não votaram; zero depois do encerramento.")] int Faltam);

/// <summary>Um motivo com que o julgamento pode ser decidido.</summary>
public sealed record MotivoAceitoNoJulgamentoDto(Guid Id, string Nome, CodigoComRotulo<SentidoDoMotivo> Sentido);

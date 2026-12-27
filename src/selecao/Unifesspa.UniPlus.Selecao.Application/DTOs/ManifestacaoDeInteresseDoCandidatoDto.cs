namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>A manifestação de interesse como o candidato a vê: o curso e cada chamada com prazo, com o que ele confirmou.</summary>
/// <param name="SituacaoSemChamada">Por que não há chamada com prazo. Só vem quando <c>chamadas</c> está vazia; nos demais casos é nulo.</param>
/// <param name="Curso">O curso da lista de espera em que o candidato concorre; nulo quando a inscrição tem duas opções e não indica em qual.</param>
/// <param name="Chamadas">As chamadas que têm prazo definido, uma para cada prazo em vigor, em ordem crescente do número. Nunca é nula; vem vazia quando nenhuma chamada tem prazo.</param>
public sealed record ManifestacaoDeInteresseDoCandidatoDto(
    CodigoComRotulo<SituacaoSemChamadaComPrazo>? SituacaoSemChamada,
    CursoDaManifestacaoDto? Curso,
    IReadOnlyList<ChamadaDaManifestacaoDoCandidatoDto> Chamadas);

/// <summary>Uma chamada com prazo, e a confirmação do candidato nela.</summary>
/// <param name="NumeroDaChamada">O número da chamada, a partir de 1. É o que o pedido de confirmação envia.</param>
/// <param name="Inicio">Quando o prazo começa; o instante já faz parte do prazo.</param>
/// <param name="Fim">A data-limite; o instante ainda faz parte do prazo.</param>
/// <param name="Situacao">A situação da chamada para este candidato. <c>CONFIRMADA</c> prevalece sobre as datas: quem confirmou continua com ela depois do fim ou do adiamento do prazo. Sem confirmação, <c>JA_CONVOCADA</c> também prevalece sobre as datas: no processo que pede a confirmação uma só vez, quem já foi convocado não confirma.</param>
/// <param name="ManifestacaoDeInteresse">A regra do processo para esta chamada: se o interesse se manifesta uma só vez ou se se confirma a cada chamada. Vale a versão da configuração guardada no prazo. Não diz se a pessoa já confirmou: isso está em <c>confirmacao</c>.</param>
/// <param name="Confirmacao">O comprovante da confirmação nesta chamada. Só vem na situação <c>CONFIRMADA</c>; nas demais é nulo.</param>
public sealed record ChamadaDaManifestacaoDoCandidatoDto(
    int NumeroDaChamada,
    DateTimeOffset Inicio,
    DateTimeOffset Fim,
    CodigoComRotulo<SituacaoDaChamadaDoCandidato> Situacao,
    CodigoComRotulo<ManifestacaoDeInteresse> ManifestacaoDeInteresse,
    ComprovanteDaManifestacaoDto? Confirmacao);

/// <summary>O curso a que a manifestação de interesse se refere.</summary>
/// <param name="OfertaCursoId">A oferta de curso escolhida na inscrição.</param>
/// <param name="Nome">O nome da oferta na versão do processo em que a inscrição foi enviada; nulo se essa versão não puder ser lida.</param>
public sealed record CursoDaManifestacaoDto(Guid OfertaCursoId, string? Nome);

/// <summary>O comprovante da confirmação de interesse. Não traz o nome nem o CPF: identifica o candidato pelo número da inscrição.</summary>
/// <param name="ConfirmacaoId">O identificador da confirmação.</param>
/// <param name="NumeroInscricao">O número da inscrição que confirmou.</param>
/// <param name="ProcessoSeletivoId">O processo seletivo.</param>
/// <param name="NomeDoProcesso">O nome do processo seletivo.</param>
/// <param name="NumeroDaChamada">O número da chamada em que o interesse foi confirmado.</param>
/// <param name="Curso">O curso da lista de espera em que o candidato concorre; nulo quando a inscrição tem duas opções e não indica em qual.</param>
/// <param name="ConfirmadaEm">A data e a hora em que o sistema registrou a confirmação.</param>
public sealed record ComprovanteDaManifestacaoDto(
    Guid ConfirmacaoId,
    string NumeroInscricao,
    Guid ProcessoSeletivoId,
    string NomeDoProcesso,
    int NumeroDaChamada,
    CursoDaManifestacaoDto? Curso,
    DateTimeOffset ConfirmadaEm);

namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que se lê da sessão para a pessoa convocada. A existência da sala em que a banca se reúne sem ela não aparece aqui de forma alguma; a banca
/// e a versão servem só para achar o nome da etapa e não saem na resposta.
/// </summary>
/// <param name="IniciaEm">O início da sessão.</param>
/// <param name="TerminaEm">O término da sessão.</param>
/// <param name="Forma">A forma da sessão.</param>
/// <param name="Local">O local da sessão presencial; nulo na videoconferência.</param>
/// <param name="LinkDaEntrevista">O link da sala em que a pessoa é ouvida; nulo enquanto não é informado.</param>
/// <param name="BancaId">A banca que marcou a sessão.</param>
/// <param name="VersaoConfiguracaoId">A versão da configuração que a chamada da sessão segue.</param>
public sealed record SessaoDaPessoaConvocada(
    DateTimeOffset IniciaEm, DateTimeOffset TerminaEm, FormaDaSessao Forma, string? Local, LinkDaSalaCifrado? LinkDaEntrevista,
    Guid BancaId, Guid VersaoConfiguracaoId);

namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma inscrição lida para a banca, com o texto do parecer dela ainda cifrado.</summary>
internal sealed record ParecerLido(LinhaDoParecer Linha, InscricaoComParecerDto Inscricao, TextoSensivelCifrado? Texto);

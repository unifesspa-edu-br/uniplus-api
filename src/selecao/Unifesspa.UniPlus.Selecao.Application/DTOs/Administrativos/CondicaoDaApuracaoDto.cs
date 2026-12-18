namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;

public sealed record CondicaoDaApuracaoDto(
    int Posicao,
    string Tipo,
    int EdicaoDoExame,
    CodigoComRotulo<SituacaoDaApuracao> Situacao,
    EvidenciaDaCondicaoDto Evidencia);

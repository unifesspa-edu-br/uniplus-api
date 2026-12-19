namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record CondicaoDaApuracaoDto(
    int Posicao,
    string Tipo,
    int EdicaoDoExame,
    CodigoComRotulo<SituacaoDaCondicao> Situacao,
    EvidenciaDaCondicaoDto Evidencia);

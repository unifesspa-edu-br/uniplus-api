namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record CondicaoDaApuracaoDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.posicao")] int Posicao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.tipo")] string Tipo,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.edicao")] int EdicaoDoExame,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.situacao")] CodigoComRotulo<SituacaoDaApuracao> Situacao,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.evidencia")] EvidenciaDaCondicaoDto Evidencia);

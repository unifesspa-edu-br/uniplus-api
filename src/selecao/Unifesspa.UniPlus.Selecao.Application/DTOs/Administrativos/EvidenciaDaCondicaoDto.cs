namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;

public sealed record EvidenciaDaCondicaoDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.forma")] CodigoComRotulo<FormaDaEvidenciaDaApuracao> Forma,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.partes_recebidas")] int? PartesRecebidas,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Publico, Fonte = "selecao.apuracao.total_de_partes")] int? TotalDePartes);

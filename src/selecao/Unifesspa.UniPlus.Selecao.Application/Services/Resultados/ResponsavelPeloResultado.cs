namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Quem responde pelo resultado: a banca do parecer e a unidade da fase dela ou, sem parecer, só a unidade da fase do item
/// publicado.
/// </summary>
internal static class ResponsavelPeloResultado
{
    public static ResponsavelPeloResultadoDto DaBanca(BancaNaVersaoPublicada banca, Guid versaoConfiguracaoId) =>
        new(new(banca.Tipo.Codigo.Codigo(), banca.Tipo.Nome), Unidade(banca.Fase, versaoConfiguracaoId));

    public static ResponsavelPeloResultadoDto DaFaseDoItem(PublicacaoDaClassificacao publicacao)
    {
        Guid versaoId = publicacao.Vigente.VersaoConfiguracaoId;
        FaseCronograma fase = publicacao.Item.Fase ?? throw DadoAusenteNaVersao.Erro(versaoId, "a fase do item publicado");

        return new(Banca: null, Unidade(fase, versaoId));
    }

    public static ResponsavelPeloResultadoDto DaFase(FaseCronograma fase, Guid versaoConfiguracaoId) =>
        new(Banca: null, Unidade(fase, versaoConfiguracaoId));

    // A publicação recusa a fase sem unidade responsável: a ausência é defeito do documento publicado.
    private static UnidadeResponsavelPeloResultadoDto Unidade(FaseCronograma fase, Guid versaoConfiguracaoId)
    {
        UnidadeResponsavelSnapshot unidade = fase.UnidadeResponsavel
            ?? throw DadoAusenteNaVersao.Erro(versaoConfiguracaoId, "a unidade responsável pela fase");

        return new(unidade.Codigo, unidade.Sigla, unidade.Nome);
    }
}

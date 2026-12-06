namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

public sealed class TextosDeAjudaDeIdentidadeDeGeneroEOrientacaoSexualSeedTests
{
    [Fact]
    public void Seed_GeneroEOrientacao_TextosCabemENaoRepetemDescricao()
    {
        Guid[] ids = [.. DadoCandidatoSeed.Itens.Where(d => d.Codigo is "IDENTIDADE_GENERO" or "ORIENTACAO_SEXUAL").Select(d => d.Id)];
        DadoValorDominioSeedItem[] itens = [.. DadoValorDominioSeed.Itens.Where(v => ids.Contains(v.DadoCandidatoId))];
        ids.Should().HaveCount(2);
        itens.Should().HaveCount(12);
        itens.Where(v => v.Codigo == "PREFIRO_NAO_INFORMAR").Should().HaveCount(2).And.OnlyContain(v => v.Orientacao == null);
        foreach (DadoValorDominioSeedItem item in itens.Where(v => v.Codigo != "PREFIRO_NAO_INFORMAR"))
        {
            item.Orientacao.Should().NotBeNullOrEmpty();
            item.Orientacao!.Length.Should().BeLessThanOrEqualTo(DadoValorDominio.OrientacaoMaxLength);
            item.Orientacao.Should().NotContain(item.Descricao, because: "a ajuda não repete o nome da opção");
        }
    }
}

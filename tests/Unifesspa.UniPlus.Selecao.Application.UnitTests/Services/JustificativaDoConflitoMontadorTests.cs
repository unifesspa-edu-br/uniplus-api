namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class JustificativaDoConflitoMontadorTests
{
    [Fact]
    public void Montar_ComJustificativaDaDecisao_DevolveTexto()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada configuracao, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        Guid decisao = conflito.Decisoes[0].Id;
        DadosDosCandidatosDoConflito dados = DadosDosCandidatosDoConflito.Vazio with { Justificativas = new Dictionary<Guid, string> { [decisao] = "Escolha fictícia" } };
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, true, Guid.Empty, 2024, dados, false)[0];
        resultado.Cursos.Single(c => c.DecisaoVigente?.Id == decisao).DecisaoVigente!.Justificativa.Should().Be("Escolha fictícia");
    }

    [Fact]
    public void Montar_SemJustificativaDaDecisao_OmitePropriedadeNoJson()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada configuracao, _) = ConflitoDoRetornoDoInepMontadorTests.CenarioDeCursoNovo();
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, false, Guid.Empty, 2024, DadosDosCandidatosDoConflito.Vazio, false)[0];
        DecisaoVigenteDoConflitoDto decisao = resultado.Cursos.Single(c => c.DecisaoVigente is not null).DecisaoVigente!;
        decisao.Justificativa.Should().BeNull();
        JsonSerializer.Serialize(decisao).Should().NotContain("Justificativa");
    }

    [Fact]
    public void ToString_ComJustificativa_NaoRevelaTexto()
    {
        DecisaoVigenteDoConflitoDto decisao = new(Guid.NewGuid(), 1, "Pessoa fictícia", DateTimeOffset.UnixEpoch, "Escolha fictícia");
        decisao.ToString().Should().NotContain("Escolha fictícia");
    }
}

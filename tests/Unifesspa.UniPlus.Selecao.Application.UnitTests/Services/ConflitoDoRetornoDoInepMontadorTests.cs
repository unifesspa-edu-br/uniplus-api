namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConflitoDoRetornoDoInepMontadorTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Montar_NumerosIguais_ProtegeNumeroEInformaIgualdade(bool permitido)
    {
        (_, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(Guid.NewGuid());
        LinhaDoConflito[] linhas = [Linha(1, "111111111111"), Linha(2, "111111111111"), Linha(3, "222222222222")];
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [], linhas, []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, permitido)[0];
        string json = JsonSerializer.Serialize(resultado);
        json.Should().NotContain("111111111111").And.NotContain("222222222222");
        resultado.Linhas[0].MesmoNumeroDoEnemQue.Should().Equal(2);
        resultado.Linhas[2].MesmoNumeroDoEnemQue.Should().BeEmpty();
        resultado.Linhas[0].NumeroDeInscricaoNoEnemMascarado.Should().Be(permitido ? "•••••••" : null);
        if (!permitido) json.Should().NotContain("NumeroDeInscricaoNoEnemMascarado");
    }

    [Fact]
    public void Montar_CursoComDecisao_DeixaDeEstarPendente()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [curso], [], []);
        ConflitoDoRetornoDoInepDto pendente = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(null), false)[0];
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), curso, Guid.NewGuid(), 3, "Pessoa fictícia", DateTimeOffset.UnixEpoch);
        ConflitoDoRetornoDoInepDto decidido = ConflitoDoRetornoDoInepMontador.Montar([conflito with { Decisoes = [decisao] }], Configuracao(null), false)[0];
        pendente.Pendente.Should().BeTrue();
        pendente.Cursos[0].Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
        pendente.Cursos[0].ValoresDasLinhas.Should().BeEmpty();
        decidido.Pendente.Should().BeFalse();
        decidido.Cursos[0].DecisaoVigente!.Id.Should().Be(decisao.Id);
    }

    [Fact]
    public void Montar_AvaliacaoSemPrecisao_UsaMaiorPrecisaoEIndicaMaiorNota()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(curso, "A", 10.12344m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(curso, "A", 10.12346m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(null), false)[0].Cursos[0];
        resultado.ValoresDasLinhas.Select(static valor => valor.ValorNaPrecisao).Should().Equal(10.1234m, 10.1235m);
        resultado.LinhaIndicada.Should().Be(2);
    }

    [Fact]
    public void Montar_NotasDistintas_IndicaMaiorNaPrecisao()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(curso, "A", 8m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(curso, "A", 9m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()), false)[0].Cursos[0];
        resultado.LinhaIndicada.Should().Be(2);
        resultado.ValoresDasLinhas.Select(static v => v.ValorNaPrecisao).Should().Equal(8m, 9m);
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(5, null)]
    public void Montar_NotasIguais_DesempataPorAreaOuMantemEmpate(int segundaNota, int? indicada)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = LinhaComNota(1, curso, 5);
        LinhaDoConflito segunda = LinhaComNota(2, curso, segundaNota);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], ConfiguracaoComDesempate(), false)[0].Cursos[0];
        resultado.LinhaIndicada.Should().Be(indicada);
        resultado.AreaQueDecidiu.Should().Be(indicada is null ? null : "REDACAO");
    }

    [Fact]
    public void Montar_DoisCursos_IndicaLinhaConformeValorDeCadaCurso()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(cursoA, "A", 9m, 1m), new(cursoB, "B", 5m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(cursoA, "A", 6m, 1m), new(cursoB, "B", 8m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [cursoA, cursoB], [primeira, segunda], []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar(
            [conflito], Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()), false)[0];
        resultado.Cursos.Single(c => c.OfertaCursoId == cursoA).LinhaIndicada.Should().Be(1);
        resultado.Cursos.Single(c => c.OfertaCursoId == cursoB).LinhaIndicada.Should().Be(2);
    }

    [Fact]
    public void Montar_ConflitosComEPendente_OrdenaPendentesPrimeiro()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep pendente = new(Guid.NewGuid(), Guid.NewGuid(), null, true, [curso], [], []);
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), curso, Guid.NewGuid(), 1, "Pessoa fictícia", DateTimeOffset.UnixEpoch);
        ConflitoDoRetornoDoInep decidido = pendente with { OcorrenciaId = Guid.NewGuid(), Decisoes = [decisao] };
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = ConflitoDoRetornoDoInepMontador.Montar([decidido, pendente], Configuracao(null), false);
        resultado.Select(static c => c.OcorrenciaId).Should().Equal(pendente.OcorrenciaId, decidido.OcorrenciaId);
    }

    private static LinhaDoConflito LinhaComNota(int numero, Guid curso, decimal nota) =>
        new(Guid.NewGuid(), numero, numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)], [new(curso, "A", 8m, 1m)]);

    private static ConfiguracaoPublicada ConfiguracaoComDesempate()
    {
        ConfiguracaoPublicada original = Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem());
        var regra = ReferenciaRegra.De(RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo(), "v1", new string('a', 64));
        CriterioDesempate criterio = CriterioDesempate.Criar(1, regra, new ParametrosDesempateMaiorNotaAreaEnem(["REDACAO"])).Value!;
        return new(original.Cronograma, new AvaliacaoDeclarada([], [criterio], original.Avaliacao.Classificacao), original.Vagas,
            original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

    private static ConfiguracaoPublicada Configuracao(ConfiguracaoClassificacao? classificacao)
    {
        (_, ConfiguracaoPublicada original) = DivulgacaoDeTeste.VersaoConforme(Guid.NewGuid());
        return new(original.Cronograma, new AvaliacaoDeclarada([], [], classificacao), original.Vagas, original.Exigencias,
            original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

    private static LinhaDoConflito Linha(int numero, string inscricao) => new(Guid.NewGuid(), numero, inscricao, [], []);
}

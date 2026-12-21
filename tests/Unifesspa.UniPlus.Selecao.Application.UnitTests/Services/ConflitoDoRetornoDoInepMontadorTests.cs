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
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [], linhas, []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, permitido, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        string json = JsonSerializer.Serialize(resultado);
        json.Should().NotContain("111111111111").And.NotContain("222222222222");
        resultado.Linhas[0].MesmoNumeroDoEnemQue.Should().Equal(2);
        resultado.Linhas[2].MesmoNumeroDoEnemQue.Should().BeEmpty();
        resultado.Linhas[0].NumeroDeInscricaoNoEnemMascarado.Should().Be(permitido ? "•••••••" : null);
        if (!permitido) json.Should().NotContain("NumeroDeInscricaoNoEnemMascarado");
    }

    [Fact]
    public void Montar_ConflitoVigenteSemLinhas_RetornaPendenteSemCursos()
    {
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [], [], []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(null), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Situacao.Pendente.Should().BeTrue();
        resultado.Cursos.Should().BeEmpty();
    }

    [Fact]
    public void Montar_SemLinhasComDecisao_ContinuaPendente()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [], []);
        ConflitoDoRetornoDoInepDto pendente = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(null), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), curso, Guid.NewGuid(), 3, "Pessoa fictícia", DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]));
        ConflitoDoRetornoDoInepDto decidido = ConflitoDoRetornoDoInepMontador.Montar([conflito with { Decisoes = [decisao] }], Configuracao(null), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        pendente.Situacao.Pendente.Should().BeTrue();
        pendente.Cursos[0].Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
        pendente.Cursos[0].ValoresDasLinhas.Should().BeEmpty();
        decidido.Situacao.Pendente.Should().BeTrue();
        decidido.Cursos[0].DecisaoVigente!.Id.Should().Be(decisao.Id);
    }

    [Fact]
    public void Montar_AvaliacaoSemPrecisao_UsaMaiorPrecisaoEIndicaMaiorNota()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(curso, "A", 10.12344m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(curso, "A", 10.12346m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(null), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0].Cursos[0];
        resultado.ValoresDasLinhas.Select(static valor => valor.ValorNaPrecisao).Should().Equal(10.1234m, 10.1235m);
        resultado.LinhaIndicada.Should().Be(2);
    }

    [Fact]
    public void Montar_NotasDistintas_IndicaMaiorNaPrecisao()
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(curso, "A", 8m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(curso, "A", 9m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0].Cursos[0];
        resultado.LinhaIndicada.Should().Be(2);
        resultado.ValoresDasLinhas.Select(static v => v.ValorNaPrecisao).Should().Equal(8m, 9m);
        resultado.ValoresDasLinhas.Select(static valor => valor.Eliminada).Should().Equal(false, false);
        JsonSerializer.Serialize(resultado.ValoresDasLinhas).Should().Contain("\"Eliminada\":false");
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(5, null)]
    public void Montar_NotasIguais_DesempataPorAreaOuMantemEmpate(int segundaNota, int? indicada)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = LinhaComNota(1, curso, 5);
        LinhaDoConflito segunda = LinhaComNota(2, curso, segundaNota);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [primeira, segunda], []);
        CursoDoConflitoDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], ConfiguracaoComDesempate(), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0].Cursos[0];
        resultado.LinhaIndicada.Should().Be(indicada);
        resultado.AreaQueDecidiu.Should().Be(indicada is null ? null : "REDACAO");
    }

    [Fact]
    public void Montar_DoisCursos_IndicaLinhaConformeValorDeCadaCurso()
    {
        Guid cursoA = Guid.NewGuid(), cursoB = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "111111111111") with { Avaliacoes = [new(cursoA, "A", 9m, 1m), new(cursoB, "B", 5m, 1m)] };
        LinhaDoConflito segunda = Linha(2, "222222222222") with { Avaliacoes = [new(cursoA, "A", 6m, 1m), new(cursoB, "B", 8m, 1m)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [cursoA, cursoB], [primeira, segunda], []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar(
            [conflito], Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem()), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos.Single(c => c.Oferta.Id == cursoA).LinhaIndicada.Should().Be(1);
        resultado.Cursos.Single(c => c.Oferta.Id == cursoB).LinhaIndicada.Should().Be(2);
    }

    [Fact]
    public void Montar_ConflitosComEPendente_OrdenaPendentesPrimeiro()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep pendente = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [LinhaComNota(1, curso, 500)], []);
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), curso, Guid.NewGuid(), 1, "Pessoa fictícia", DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]));
        ConflitoDoRetornoDoInep decidido = pendente with { OcorrenciaId = Guid.NewGuid(), Decisoes = [decisao] };
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = ConflitoDoRetornoDoInepMontador.Montar([decidido, pendente], Configuracao(null), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false);
        resultado.Select(static c => c.OcorrenciaId).Should().Equal(pendente.OcorrenciaId, decidido.OcorrenciaId);
    }

    [Theory]
    [InlineData(false, 100, 500, 2)]
    [InlineData(true, 0, 500, 2)]
    [InlineData(false, 100, 200, null)]
    public void Montar_EliminacaoPorArea_IndicaSomenteQuemConcorre(bool zero, int notaPrimeira, int notaSegunda, int? indicada)
    {
        Guid curso = Guid.NewGuid();
        LinhaDoConflito primeira = LinhaComNota(1, curso, notaPrimeira);
        LinhaDoConflito segunda = LinhaComNota(2, curso, notaSegunda);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [primeira, segunda], []);
        ParametrosRegraEliminacao parametros = zero ? new ParametrosEliminacaoPorZeroEmAreaDoEnem() : new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400);
        ConflitoDoRetornoDoInepDto montado = ConflitoDoRetornoDoInepMontador.Montar([conflito], ConfiguracaoComEliminacao(parametros), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        CursoDoConflitoDto resultado = montado.Cursos[0];
        if (indicada is not null) montado.Situacao.Pendente.Should().BeTrue();
        resultado.LinhaIndicada.Should().Be(indicada);
        resultado.ValoresDasLinhas.Select(static valor => valor.NumeroDaLinha).Should().Equal(1, 2);
        resultado.ValoresDasLinhas.Select(static valor => valor.Eliminada).Should().Equal(true, indicada is null);
        JsonSerializer.Serialize(resultado.ValoresDasLinhas).Should().Contain("\"Eliminada\":true");
        if (indicada is null) resultado.Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
    }

    [Fact]
    public void Montar_NenhumaLinhaConcorre_CursoNaoFicaPendente()
    {
        Guid curso = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [curso], [LinhaComNota(1, curso, 100), LinhaComNota(2, curso, 200)], []);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400)), false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos[0].Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
        resultado.Cursos[0].DecisaoVigente.Should().BeNull();
        resultado.Situacao.Pendente.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Montar_SemNotaValidaEmUmCurso_ConsideraSituacaoDoOutro(bool decidido)
    {
        Guid etapa = Guid.NewGuid(), semNota = Guid.NewGuid(), outro = Guid.NewGuid();
        LinhaDoConflito linha = Linha(1, "1") with { Avaliacoes = [new(semNota, "A", 4, 1), new(outro, "B", 8, 1)] };
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), outro, Guid.NewGuid(), 1, "Pessoa fictícia", DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]));
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [semNota, outro], [linha], decidido ? [decisao] : []);
        ConfiguracaoPublicada configuracao = ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5));
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, false, etapa, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos.Single(c => c.Oferta.Id == semNota).Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
        resultado.Cursos.Single(c => c.Oferta.Id == semNota).DecisaoVigente.Should().BeNull();
        resultado.Situacao.Pendente.Should().Be(!decidido);
    }

    [Fact]
    public void Montar_EliminacaoPelaNotaDaEtapa_ApuradaParaCadaCurso()
    {
        Guid etapa = Guid.NewGuid(), primeiroCurso = Guid.NewGuid(), segundoCurso = Guid.NewGuid();
        LinhaDoConflito primeira = Linha(1, "1") with { Avaliacoes = [new(primeiroCurso, "A", 4, 1), new(segundoCurso, "B", 9, 1)] };
        LinhaDoConflito segunda = Linha(2, "2") with { Avaliacoes = [new(primeiroCurso, "A", 8, 1), new(segundoCurso, "B", 7, 1)] };
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [primeiroCurso, segundoCurso], [primeira, segunda], []);
        ConfiguracaoPublicada configuracao = ConfiguracaoComEliminacao(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapa, 5));
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], configuracao, false, etapa, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Cursos.Single(c => c.Oferta.Id == primeiroCurso).LinhaIndicada.Should().Be(2);
        resultado.Cursos.Single(c => c.Oferta.Id == segundoCurso).LinhaIndicada.Should().Be(1);
        resultado.Cursos.Single(c => c.Oferta.Id == primeiroCurso).ValoresDasLinhas.Select(static valor => valor.Eliminada).Should().Equal(true, false);
        resultado.Cursos.Single(c => c.Oferta.Id == segundoCurso).ValoresDasLinhas.Select(static valor => valor.Eliminada).Should().Equal(false, false);
    }


    [Fact]
    public void Montar_CursoNovoComLinhaConcorrente_PreencheValoresEFicaPendente()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = CenarioDeCursoNovo();
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], edital, false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Situacao.Pendente.Should().BeTrue();
        resultado.Cursos.Single(c => c.Oferta.Id == curso).ValoresDasLinhas.Should().ContainSingle().Which.ValorNaPrecisao.Should().Be(500m);
    }

    [Fact]
    public void Montar_CursoNovoComLinhaEliminada_NaoFicaPendente()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = CenarioDeCursoNovo(true);
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito], edital, false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Situacao.Pendente.Should().BeFalse();
        resultado.Cursos.Single(c => c.Oferta.Id == curso).Motivo.Codigo.Should().Be("NENHUMA_LINHA_CONCORRE");
    }

    [Fact]
    public void Montar_CursoNovoComDecisao_NaoFicaPendente()
    {
        (ConflitoDoRetornoDoInep conflito, ConfiguracaoPublicada edital, Guid curso) = CenarioDeCursoNovo();
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), curso, conflito.Linhas[0].Id, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]));
        ConflitoDoRetornoDoInepDto resultado = ConflitoDoRetornoDoInepMontador.Montar([conflito with { Decisoes = [.. conflito.Decisoes, decisao] }], edital, false, Guid.Empty, 2024, new(new Dictionary<Guid, IdentificacaoDoInscrito>(), new Dictionary<Guid, IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.DTOs.OfertaEscolhidaDto>>(), new Dictionary<Guid, string>()), false)[0];
        resultado.Situacao.Pendente.Should().BeFalse();
    }

    internal static (ConflitoDoRetornoDoInep, ConfiguracaoPublicada, Guid) CenarioDeCursoNovo(bool eliminada = false)
    {
        Guid primeiro = Guid.NewGuid(), novo = Guid.NewGuid(), linhaId = Guid.NewGuid();
        string[] areas = ["REDACAO", "CIENCIAS_DA_NATUREZA", "CIENCIAS_HUMANAS", "LINGUAGENS", "MATEMATICA"];
        LinhaDoConflito linha = new(linhaId, 1, "1", [.. areas.Select(a => new NotaDoConflito(a, eliminada ? 100m : 500m, SituacaoDaProvaNoEnem.Presente))], [new(primeiro, "TECNOLOGICA", 500m, 1m)]);
        DecisaoVigenteDoConflito decisao = new(Guid.NewGuid(), primeiro, linhaId, 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([1]));
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [primeiro, novo], [linha], [decisao]);
        return (conflito, EditalComCursos(primeiro, novo, eliminada), novo);
    }

    private static ConfiguracaoPublicada EditalComCursos(Guid primeiro, Guid novo, bool eliminada)
    {
        ConfiguracaoPublicada original = eliminada ? ConfiguracaoComEliminacao(new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400)) : Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem());
        ConfiguracaoDistribuicaoVagas[] ofertas = [ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("TECNOLOGICA", "Tecnológica"), ofertaCursoOrigemId: primeiro), ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia(grupoAreaEnem: ("TECNOLOGICA", "Tecnológica"), ofertaCursoOrigemId: novo)];
        VagasDeclaradas vagas = new(ofertas, original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada, original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado, original.Vagas.Preenchimento);
        return new(original.Cronograma, original.Avaliacao, vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa, original.IdentificadorLegivel);
    }

    internal static ConfiguracaoPublicada ConfiguracaoComEliminacao(ParametrosRegraEliminacao parametros)
    {
        ReferenciaRegra referencia = ReferenciaRegra.De(parametros.RegraCorrespondente().Codigo(), "v1", new string('a', 64));
        RegraEliminacao regra = RegraEliminacao.Criar(referencia, parametros).Value!;
        return Configuracao(ClassificacaoComEliminacao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem(), regra));
    }

    private static ConfiguracaoClassificacao ClassificacaoComEliminacao(ConfiguracaoClassificacao original, RegraEliminacao regra) =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = original.RegraCalculo,
            RegraArredondamento = original.RegraArredondamento,
            CasasArredondamento = original.CasasArredondamento,
            RegraOrdemAlocacao = original.RegraOrdemAlocacao,
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = original.ResolucaoPesoAreaEnem,
            QuadroPesoAreaEnem = [.. original.QuadroPesoAreaEnem],
            EscalaNotaFinal = original.EscalaNotaFinal,
            RegrasEliminacao = [regra],
        }).Value!;

    private static LinhaDoConflito LinhaComNota(int numero, Guid curso, decimal nota) =>
        new(Guid.NewGuid(), numero, numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [new("REDACAO", nota, SituacaoDaProvaNoEnem.Presente)], [new(curso, "A", 8m, 1m)]);

    private static ConfiguracaoPublicada ConfiguracaoComDesempate()
    {
        ConfiguracaoPublicada original = Configuracao(EtapaDaNotaDoEnemDeTeste.ClassificacaoPelosPesosDoEnem());
        ReferenciaRegra regra = ReferenciaRegra.De(RegraDeDesempate.MaiorNotaPorAreaDoEnem.Codigo(), "v1", new string('a', 64));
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

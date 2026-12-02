namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static ApoioDaAvaliacaoDoFormulario;

public class GrupoRepetivelNaAvaliacaoTests : TestesDeAvaliacao
{
    [Fact]
    public void Grupo_AvaliaCadaOcorrencia_PelasRespostasDela()
    {
        DefinicaoGrupo grupo = Grupo(
            Obrigatoriedade.Sempre, minimo: 1, maximo: 5,
            Item("PARENTESCO_MEMBRO_FAMILIA"),
            Item("SOB_GUARDA_MEMBRO_FAMILIA", exibicao: Predicado(Condicao("PARENTESCO_MEMBRO_FAMILIA", Operador.Igual, "FILHO"))));

        AvaliacaoGrupo avaliacao = AvaliarDefinicao(
            ComGrupo(grupo),
            EntradaComGrupo(paginaConcluida: false, [Ocorrencia("m1", ("PARENTESCO_MEMBRO_FAMILIA", "FILHO")), Ocorrencia("m2", ("PARENTESCO_MEMBRO_FAMILIA", "MAE"))])).Grupos.Single();

        avaliacao.Ocorrencias.Select(static o => o.Itens[1].Visivel).Should().Equal(Ternario.Verdadeiro, Ternario.Falso);
        avaliacao.Ocorrencias.Select(static o => o.Estado).Should().Equal(EstadoDado.Indeterminado, EstadoDado.Resolvido);
        avaliacao.Estado.Should().Be(EstadoDado.Indeterminado, "o grupo só resolve quando todas as ocorrências resolvem");
    }

    [Fact]
    public void Grupo_OsDadosDeMembroNaoEntramNosDadosDoCandidato()
    {
        AvaliacaoFormulario avaliacao = AvaliarDefinicao(
            ComGrupo(Grupo(Obrigatoriedade.Sempre, minimo: 1, maximo: 5, Item("PARENTESCO_MEMBRO_FAMILIA"))),
            EntradaComGrupo(paginaConcluida: true, [Ocorrencia("m1", ("PARENTESCO_MEMBRO_FAMILIA", "MAE"))]));

        avaliacao.Dados.Should().NotContainKey("PARENTESCO_MEMBRO_FAMILIA");
        avaliacao.Grupos.Single().Estado.Should().Be(EstadoDado.Resolvido);
        avaliacao.Grupos.Single().Ocorrencias.Single().Dados["PARENTESCO_MEMBRO_FAMILIA"].Estado.Should().Be(EstadoDado.Resolvido);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Grupo_ContagemForaDoIntervalo_NaoValeComoResposta(int quantas, bool valida)
    {
        DefinicaoGrupo grupo = Grupo(Obrigatoriedade.Sempre, minimo: 2, maximo: 3, Item("PARENTESCO_MEMBRO_FAMILIA"));
        (string, (string, object)[])[] ocorrencias = [.. Enumerable.Range(0, quantas).Select(i => Ocorrencia($"m{i}", ("PARENTESCO_MEMBRO_FAMILIA", "MAE")))];

        AvaliacaoGrupo avaliacao = AvaliarDefinicao(ComGrupo(grupo), EntradaComGrupo(paginaConcluida: true, ocorrencias)).Grupos.Single();

        avaliacao.ContagemValida.Should().Be(valida);
        avaliacao.Estado.Should().Be(valida ? EstadoDado.Resolvido : EstadoDado.Indeterminado);
    }

    [Fact]
    public void Grupo_SemMaximo_AceitaQualquerQuantidadeDeOcorrencias()
    {
        DefinicaoGrupo grupo = Grupo(Obrigatoriedade.Sempre, minimo: 1, maximo: null, Item("PARENTESCO_MEMBRO_FAMILIA"));
        (string, (string, object)[])[] ocorrencias = [.. Enumerable.Range(0, 1000).Select(i => Ocorrencia($"m{i}", ("PARENTESCO_MEMBRO_FAMILIA", "MAE")))];

        AvaliacaoGrupo avaliacao = AvaliarDefinicao(ComGrupo(grupo), EntradaComGrupo(paginaConcluida: true, ocorrencias)).Grupos.Single();

        avaliacao.ContagemValida.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, EstadoDado.Resolvido)]
    [InlineData(1, EstadoDado.Indeterminado)]
    public void GrupoObrigatorio_ListaVazia_ResolveSoComMinimoZero(int minimo, EstadoDado esperado)
    {
        AvaliacaoGrupo avaliacao = AvaliarDefinicao(
            ComGrupo(Grupo(Obrigatoriedade.Sempre, minimo, maximo: 5, Item("PARENTESCO_MEMBRO_FAMILIA"))),
            EntradaComGrupo(paginaConcluida: true, [])).Grupos.Single();

        avaliacao.Estado.Should().Be(esperado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GrupoOpcional_ListaVazia_EhNaoInformado_MesmoComMinimoAcimaDeZero(bool paginaConcluida)
    {
        AvaliacaoGrupo avaliacao = AvaliarDefinicao(
            ComGrupo(Grupo(Obrigatoriedade.Nunca, minimo: 2, maximo: 5, Item("PARENTESCO_MEMBRO_FAMILIA"))),
            EntradaComGrupo(paginaConcluida, [])).Grupos.Single();

        avaliacao.ContagemValida.Should().BeTrue("o opcional aceita zero ocorrência");
        avaliacao.Estado.Should().Be(EstadoDado.NaoInformado, "a lista vazia é resposta, mesmo com a página aberta");
    }

    [Theory]
    [InlineData(true, EstadoDado.NaoInformado)]
    [InlineData(false, EstadoDado.Indeterminado)]
    public void GrupoOpcional_SemResposta_SoViraNaoInformadoComAPaginaConcluida(bool paginaConcluida, EstadoDado esperado)
    {
        AvaliacaoGrupo avaliacao = AvaliarDefinicao(
            ComGrupo(Grupo(Obrigatoriedade.Nunca, minimo: 0, maximo: 5, Item("PARENTESCO_MEMBRO_FAMILIA"))),
            Entrada(paginaConcluida)).Grupos.Single();

        avaliacao.Estado.Should().Be(esperado);
    }

    [Fact]
    public void Grupo_OcorrenciasComAMesmaIdentidade_SaoRecusadas()
    {
        Action avaliar = () => AvaliarDefinicao(
            ComGrupo(Grupo(Obrigatoriedade.Sempre, minimo: 1, maximo: 5, Item("PARENTESCO_MEMBRO_FAMILIA"))),
            EntradaComGrupo(paginaConcluida: true, [Ocorrencia("m1", ("PARENTESCO_MEMBRO_FAMILIA", "MAE")), Ocorrencia("m1", ("PARENTESCO_MEMBRO_FAMILIA", "PAI"))]));

        avaliar.Should().Throw<ArgumentException>().WithMessage("*'m1'*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Ocorrencia_SemIdentidade_EhRecusada(string id)
    {
        Action criar = () => _ = new OcorrenciaRespondida(id, new Dictionary<string, JsonElement>(StringComparer.Ordinal));

        criar.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(new[] { "PROPRIO_CANDIDATO", "PAI_OU_MAE" }, true)]
    [InlineData(new[] { "PAI_OU_MAE" }, false)]
    [InlineData(new[] { "PROPRIO_CANDIDATO", "PROPRIO_CANDIDATO" }, false)]
    public void GrupoQueIncluiOCandidato_ValeSoComExatamenteUmaOcorrenciaDele(string[] parentescos, bool valida)
    {
        DefinicaoGrupo grupo = new("COMPOSICAO", exibicao: null, Obrigatoriedade.Sempre, minimo: 1, maximo: null, [Item("PARENTESCO_MEMBRO_FAMILIA")], incluiCandidato: true);
        (string, (string, object)[])[] ocorrencias = [.. parentescos.Select((p, i) => Ocorrencia($"m{i}", ("PARENTESCO_MEMBRO_FAMILIA", p)))];

        AvaliacaoGrupo avaliacao = AvaliarDefinicao(ComGrupo(grupo), EntradaComGrupo(paginaConcluida: true, ocorrencias)).Grupos.Single();

        avaliacao.OcorrenciaDoCandidatoValida.Should().Be(valida);
        avaliacao.Estado.Should().Be(valida ? EstadoDado.Resolvido : EstadoDado.Indeterminado);
    }

    [Fact]
    public void GrupoOpcionalQueIncluiOCandidato_ListaVazia_EhNaoInformado()
    {
        DefinicaoGrupo grupo = new("COMPOSICAO", exibicao: null, Obrigatoriedade.Nunca, minimo: 1, maximo: null, [Item("PARENTESCO_MEMBRO_FAMILIA")], incluiCandidato: true);

        AvaliacaoGrupo avaliacao = AvaliarDefinicao(ComGrupo(grupo), EntradaComGrupo(paginaConcluida: false, [])).Grupos.Single();

        avaliacao.OcorrenciaDoCandidatoValida.Should().BeTrue("a lista vazia não tem ocorrência do candidato a conferir");
        avaliacao.Estado.Should().Be(EstadoDado.NaoInformado);
    }

    private static DefinicaoFormulario FormularioComGrupoExibidoSoParaQuemConcorrePorRenda() => new(
        [new DefinicaoPagina(
            Pagina,
            exibicao: null,
            [Item("CONCORRER_RENDA")],
            [new DefinicaoGrupo(
                "COMPOSICAO",
                Predicado(Condicao("CONCORRER_RENDA", Operador.Igual, true)),
                Obrigatoriedade.Sempre,
                minimo: 1,
                maximo: 5,
                [Item("PARENTESCO_MEMBRO_FAMILIA")],
                incluiCandidato: false)])],
        termos: [],
        derivacoes: []);

    [Fact]
    public void GrupoOculto_EhNaoAplicavel_MesmoComOcorrenciaGravada()
    {
        AvaliacaoGrupo avaliacao = AvaliarDefinicao(
            FormularioComGrupoExibidoSoParaQuemConcorrePorRenda(),
            EntradaComGrupo(paginaConcluida: true, [Ocorrencia("m1", ("PARENTESCO_MEMBRO_FAMILIA", "MAE"))], ("CONCORRER_RENDA", false))).Grupos.Single();

        avaliacao.Visivel.Should().Be(Ternario.Falso);
        avaliacao.Estado.Should().Be(EstadoDado.NaoAplicavel);
        avaliacao.Ocorrencias.Should().BeEmpty();
    }

    private static readonly DateOnly Referencia = new(2027, 1, 29);
    private static readonly Dictionary<string, DateOnly> DatasDaFamilia = new(StringComparer.Ordinal)
    {
        [IdadeDoMembro.Idade] = Referencia,
        [IdadeDoMembro.Maioridade] = Referencia,
    };

    [Theory]
    [InlineData("2009-01-30", 17, false)]
    [InlineData("2009-01-29", 18, true)]
    [InlineData("2009-01-28", 18, true)]
    public void Avaliar_AniversarioDoMembro_UsaReferenciaDaFase(string nascimento, int anos, bool maior)
    {
        EntradaAvaliacaoFormulario entrada = EntradaComGrupo(true, [Ocorrencia("irma", (IdadeDoMembro.Nascimento, nascimento))]);
        AvaliacaoOcorrencia pessoa = AvaliarFamilia(entrada);
        pessoa.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(anos);
        pessoa.Calculadas[IdadeDoMembro.Maioridade].Referencia.Should().Be(Referencia);
        pessoa.Itens[^1].Visivel.Should().Be(maior ? Ternario.Verdadeiro : Ternario.Falso);
    }

    [Fact]
    public void Avaliar_CandidataNaFamilia_UsaNascimentoDaRaizEDispensaOSubitem()
    {
        EntradaAvaliacaoFormulario entrada = EntradaComGrupo(true, [Ocorrencia("candidata",
            (CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato))], ("DATA_NASCIMENTO", "2009-01-29"));
        AvaliacaoOcorrencia pessoa = AvaliarFamilia(entrada);
        pessoa.Dados[IdadeDoMembro.Nascimento].Estado.Should().Be(EstadoDado.NaoAplicavel);
        pessoa.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(18);
        pessoa.Estado.Should().Be(EstadoDado.Resolvido);
    }

    [Fact]
    public void Avaliar_SemNascimentoDoMembro_MantemIndeterminadaACondicao()
    {
        EntradaAvaliacaoFormulario entrada = EntradaComGrupo(true, [Ocorrencia("irma")], ("DATA_NASCIMENTO", "2000-01-01"));
        AvaliacaoOcorrencia pessoa = AvaliarFamilia(entrada);
        pessoa.Calculadas.Should().BeEmpty();
        pessoa.Itens[^1].Visivel.Should().Be(Ternario.Indeterminado);
    }

    [Theory]
    [InlineData("2009-01-30", 17)]
    [InlineData("2009-01-29", 18)]
    public void Avaliar_Retificacao_PreservaReferenciaAnteriorEUsaANovaSoParaPrimeiraCitacao(string nascimento, int anos)
    {
        EntradaAvaliacaoFormulario entrada = EntradaComGrupo(true, [Ocorrencia("irma", (IdadeDoMembro.Nascimento, nascimento))]);
        OcorrenciaRespondida anterior = entrada.RespostasDosGrupos!["COMPOSICAO"].Single() with
        {
            NascimentoNaRespostaGravada = new DateOnly(2009, 1, 30),
            Calculadas = new Dictionary<string, RespostaCalculadaComData> { [IdadeDoMembro.Idade] = new(JsonSerializer.SerializeToElement(17), Referencia) },
        };
        AvaliacaoOcorrencia pessoa = AvaliarFamilia(entrada with
        {
            RespostasDosGrupos = new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> { ["COMPOSICAO"] = [anterior] },
            Referencias = new Dictionary<string, DateOnly> { [IdadeDoMembro.Maioridade] = Referencia.AddYears(1) },
        });
        pessoa.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(anos);
        pessoa.Calculadas[IdadeDoMembro.Maioridade].Resposta.GetBoolean().Should().BeTrue();
    }

    private AvaliacaoOcorrencia AvaliarFamilia(EntradaAvaliacaoFormulario entrada)
    {
        DefinicaoGrupo familia = new("COMPOSICAO", null, Obrigatoriedade.Sempre, 1, 5, [Item(CandidatoComoMembro.DadoParentesco, obrigatoriedade: Obrigatoriedade.Nunca), Item(IdadeDoMembro.Nascimento),
            Item("DECLARA_IRPF_MEMBRO_FAMILIA", Predicado(Condicao(IdadeDoMembro.Maioridade, Operador.Igual, true)), Obrigatoriedade.Nunca)], incluiCandidato: true);
        return AvaliarDefinicao(ComGrupo(familia), entrada.Referencias.Count == 0 ? entrada with { Referencias = DatasDaFamilia } : entrada).Grupos.Single().Ocorrencias.Single();
    }

    private static DefinicaoGrupo Grupo(Obrigatoriedade obrigatoriedade, int minimo, int? maximo, params DefinicaoItem[] subitens) =>
        new("COMPOSICAO", exibicao: null, obrigatoriedade, minimo, maximo, subitens, incluiCandidato: false);

    private static DefinicaoFormulario ComGrupo(DefinicaoGrupo grupo) =>
        new([new DefinicaoPagina(Pagina, exibicao: null, [], [grupo])], termos: [], derivacoes: []);

    private static (string Id, (string Dado, object Valor)[] Respostas) Ocorrencia(string id, params (string Dado, object Valor)[] respostas) =>
        (id, respostas);

    /// <summary>A entrada com as ocorrências do grupo <c>COMPOSICAO</c>, na ordem dada, e as respostas do candidato.</summary>
    private static EntradaAvaliacaoFormulario EntradaComGrupo(
        bool paginaConcluida,
        IReadOnlyList<(string Id, (string Dado, object Valor)[] Respostas)> ocorrencias,
        params (string Dado, object Valor)[] respostas) =>
        Entrada(paginaConcluida, respostas) with
        {
            RespostasDosGrupos = new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal)
            {
                ["COMPOSICAO"] = [.. ocorrencias.Select(static o => new OcorrenciaRespondida(o.Id, Respostas(o.Respostas)))],
            },
        };
}

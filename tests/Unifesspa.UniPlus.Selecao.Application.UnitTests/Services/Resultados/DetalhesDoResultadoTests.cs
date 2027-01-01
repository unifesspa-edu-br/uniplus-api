namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDosResultados;

public sealed class DetalhesDoResultadoTests
{
    private const string FaseDoResultado = "RESULTADO_FINAL";
    private const string FaseDaBancaDeOutraFase = "CLASSIFICACAO";
    private const string TextoDoParecer = "A nota de redação ficou abaixo do mínimo.";
    private const string ItemDescumprido = "item 9.3 do edital";
    private const string FisicaEmMaraba = "Física (Licenciatura) — Instituto de Ciências Exatas — Marabá — Matutino";
    private static readonly Guid BancaDaFaseDoResultado = Guid.Parse("01a26286-9fce-7d2a-b309-57955dee12a3");
    private static readonly Guid BancaDeOutraFase = Guid.Parse("01a26286-9fcd-7161-ba6e-2961719b04f5");

    [Fact(DisplayName = "A inscrição classificada mostra a oferta de curso e a modalidade da vaga, pelos nomes da versão")]
    public async Task Consultar_Classificada_CursoEModalidade()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, SituacaoNoCurso.Classificada);
        ModalidadeSelecionada modalidade = cenario.Configuracao.Vagas.DistribuicaoVagas[0].Modalidades.First();

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        ResultadoNoCursoDto noCurso = resultado.Cursos.Should().ContainSingle().Subject;
        (noCurso.Opcao, noCurso.Curso, noCurso.Situacao.Codigo).Should().Be((1, FisicaEmMaraba, "CLASSIFICADA"));
        noCurso.ModalidadeDaVaga.Should().Be(new ModalidadeDoResultadoDto(modalidade.Codigo, modalidade.Nome));
        resultado.Parecer.Should().BeNull();
    }

    [Fact(DisplayName = "As duas opções vêm na ordem das opções, cada uma com o nome do curso e a própria situação")]
    public async Task Consultar_DuasOpcoes_NaOrdemDasOpcoes()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(
            Preliminar(cenario),
            [cenario.NoCurso(SituacaoNoCurso.ListaDeEspera, opcao: 2), cenario.NoCurso(SituacaoNoCurso.NaoClassificada)]);

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Participou.Should().BeTrue();
        resultado.Cursos.Select(static noCurso => (noCurso.Opcao, noCurso.Curso, noCurso.Situacao.Codigo))
            .Should().Equal((1, FisicaEmMaraba, "NAO_CLASSIFICADA"), (2, NomeDoCurso(cenario, opcao: 2), "LISTA_DE_ESPERA"));
    }

    [Fact(DisplayName = "Com vaga no curso da segunda opção, o da primeira diz que a pessoa foi classificada em outro curso")]
    public async Task Consultar_VagaNaSegundaOpcao_SoElaTemModalidade()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(
            Preliminar(cenario),
            [cenario.NoCurso(SituacaoNoCurso.ClassificadaEmOutroCurso), cenario.NoCurso(SituacaoNoCurso.Classificada, opcao: 2)]);

        IReadOnlyList<ResultadoNoCursoDto> cursos = (await Unico(cenario)).Cursos;

        cursos.Select(static noCurso => (noCurso.Situacao.Codigo, TemVaga: noCurso.ModalidadeDaVaga is not null))
            .Should().Equal(("CLASSIFICADA_EM_OUTRO_CURSO", false), ("CLASSIFICADA", true));
    }

    [Fact(DisplayName = "A eliminação num curso não muda o outro, e o parecer é um só para a inscrição")]
    public async Task Consultar_EliminadaNumCursoSo_OutroComVaga()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(
            Preliminar(cenario),
            [cenario.NoCurso(SituacaoNoCurso.Eliminada), cenario.NoCurso(SituacaoNoCurso.Classificada, opcao: 2)],
            Parecer(cenario, cenario.Versao.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Cursos.Select(static noCurso => noCurso.Situacao.Codigo).Should().Equal("ELIMINADA", "CLASSIFICADA");
        resultado.Parecer!.Motivo.Codigo.Should().Be("NOTA_ABAIXO_DA_MINIMA");
    }

    [Theory(DisplayName = "Situação que um resultado publicado não tem é defeito")]
    [InlineData(SituacaoNoCurso.EmDisputa)]
    [InlineData(SituacaoNoCurso.ResultadoNaoDefinido)]
    public async Task Consultar_SituacaoNaoPublicavel_Lanca(SituacaoNoCurso situacao)
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, situacao);

        await ConferirODefeito(cenario, $"ato {ato.Id} traz uma situação", cenario.Inscricao.Id.ToString());
    }

    [Fact(DisplayName = "Ofertas do mesmo curso em cidades ou turnos diferentes têm nomes diferentes")]
    public async Task Consultar_MesmoCursoEmOutraCidade_NomesDiferentes()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso preliminar = Preliminar(cenario);
        AtoDoProcesso definitivo = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Definitivo, PublicadoEm.AddDays(5));
        ConfiguracaoDistribuicaoVagas[] engenhariasCivis = [.. cenario.Configuracao.Vagas.DistribuicaoVagas
            .Where(static oferta => oferta.OfertaCurso!.CursoNome == "Engenharia Civil")];
        cenario.CalculoDiz(preliminar, [NaOferta(engenhariasCivis[0])]);
        cenario.CalculoDiz(definitivo, [NaOferta(engenhariasCivis[1])]);

        IEnumerable<string> cursos = (await cenario.Consultar()).Value!.Select(static resultado => resultado.Cursos[0].Curso);

        cursos.Should().HaveCount(2).And.OnlyHaveUniqueItems()
            .And.OnlyContain(static curso => curso.StartsWith("Engenharia Civil (Bacharelado) — ", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A inscrição classificada sem vaga informada é defeito")]
    public async Task Consultar_ClassificadaSemVaga_Lanca()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, [cenario.NoCurso(SituacaoNoCurso.Classificada) with { ModalidadeDaVagaCodigo = null }]);

        await ConferirODefeito(cenario, $"ato {ato.Id} não traz a vaga", cenario.Inscricao.Id.ToString());
    }

    [Fact(DisplayName = "A inscrição eliminada mostra o motivo, os itens descumpridos e o texto decifrado")]
    public async Task Consultar_Eliminada_MotivoItensETexto()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, SituacaoNoCurso.Eliminada, Parecer(cenario, cenario.Versao.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Parecer!.Motivo.Should().Be(new MotivoDoParecerNoResultadoDto("NOTA_ABAIXO_DA_MINIMA", "Nota abaixo da mínima exigida."));
        resultado.Parecer.ItensDescumpridos.Should().Equal(ItemDescumprido);
        resultado.Parecer.Texto.Should().Be(TextoDoParecer);
    }

    [Fact(DisplayName = "A representação textual do parecer não revela o texto complementar")]
    public async Task TextoDoParecer_NaoRevelaTextoComplementar()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNoCurso.Eliminada, Parecer(cenario, cenario.Versao.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Parecer!.ToString().Should().NotContain(TextoDoParecer);
    }

    [Fact(DisplayName = "O parecer sem texto complementar não chama o cifrador")]
    public async Task Consultar_ParecerSemTexto_TextoNulo()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, SituacaoNoCurso.Eliminada, Parecer(cenario, cenario.Versao.Id) with { TextoComplementar = null });

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Parecer!.Texto.Should().BeNull();
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Sem classificação no curso não há modalidade, e sem parecer responde a unidade da fase do item")]
    [InlineData(SituacaoNoCurso.Eliminada, "ELIMINADA")]
    [InlineData(SituacaoNoCurso.ListaDeEspera, "LISTA_DE_ESPERA")]
    [InlineData(SituacaoNoCurso.ClassificadaEmOutroCurso, "CLASSIFICADA_EM_OUTRO_CURSO")]
    [InlineData(SituacaoNoCurso.NaoClassificada, "NAO_CLASSIFICADA")]
    public async Task Consultar_SemClassificacao_SemModalidade(SituacaoNoCurso situacao, string codigo)
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        string modalidade = cenario.NoCurso(SituacaoNoCurso.Classificada).ModalidadeDaVagaCodigo!;
        cenario.CalculoDiz(ato, [cenario.NoCurso(situacao) with { ModalidadeDaVagaCodigo = modalidade }]);

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        (resultado.Cursos[0].Situacao.Codigo, resultado.Cursos[0].ModalidadeDaVaga, resultado.Parecer).Should().Be((codigo, null, null));
        resultado.Responsavel!.Banca.Should().BeNull();
        resultado.Responsavel.Unidade.Sigla.Should().Be("CEPS");
    }

    [Fact(DisplayName = "Com parecer, a banca e a unidade são as da fase da banca, na versão do parecer")]
    public async Task Consultar_ParecerDeBancaDeOutraFase_BancaEUnidadeDela()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        VersaoConfiguracao doParecer = cenario.NovaVersao(c => EditalAjustadoNoTeste.ComUnidadeRenomeada(c, FaseDaBancaDeOutraFase));
        cenario.CalculoDiz(ato, SituacaoNoCurso.Eliminada, Parecer(cenario, doParecer.Id, BancaDeOutraFase, FaseDaBancaDeOutraFase));

        ResponsavelPeloResultadoDto responsavel = (await Unico(cenario)).Responsavel!;

        responsavel.Banca.Should().Be(new BancaResponsavelPeloResultadoDto("BANCA_IMPORTACAO_NOTAS_INEP", "Banca de importação das notas do INEP"));
        responsavel.Unidade.Sigla.Should().Be("CTIC");
    }

    [Fact(DisplayName = "Os cursos e o parecer são nomeados cada um pela versão que o cálculo cita")]
    public async Task Consultar_CursoEParecerEmVersoesDiferentes_CadaUmPelaSua()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        VersaoConfiguracao doCalculo = cenario.NovaVersao();
        VersaoConfiguracao doParecer = cenario.NovaVersao(EditalAjustadoNoTeste.SemOfertas);
        cenario.CalculoDiz(ato, [cenario.NoCurso(SituacaoNoCurso.Classificada)], Parecer(cenario, doParecer.Id), doCalculo.Id);

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Cursos[0].Curso.Should().Be(FisicaEmMaraba);
        resultado.Parecer.Should().NotBeNull();
        await cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(cenario.ProcessoId, doCalculo.Id, Arg.Any<CancellationToken>());
        await cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(cenario.ProcessoId, doParecer.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A versão citada por duas publicações é lida uma vez, e a já lida na publicação não é lida de novo")]
    public async Task Consultar_DuasPublicacoesMesmaVersao_LidaUmaVez()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso preliminar = Preliminar(cenario);
        AtoDoProcesso definitivo = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Definitivo, PublicadoEm.AddDays(5));
        VersaoConfiguracao citada = cenario.NovaVersao();
        ParecerDaPessoaNaClassificacao parecer = Parecer(cenario, citada.Id);
        cenario.CalculoDiz(preliminar, SituacaoNoCurso.Classificada, parecer);
        cenario.CalculoDiz(definitivo, [cenario.NoCurso(SituacaoNoCurso.Classificada)], parecer, citada.Id);

        (await cenario.Consultar()).Value.Should().HaveCount(2);

        await cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(cenario.ProcessoId, citada.Id, Arg.Any<CancellationToken>());
        await cenario.Processos.DidNotReceive().ObterVersaoDoProcessoAsync(cenario.ProcessoId, cenario.Versao.Id, Arg.Any<CancellationToken>());
        await cenario.Motivos.Received(1).ListarDaVersaoPublicadaAsync(cenario.ProcessoId, citada.NumeroVersao, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A resposta não traz quem deu o parecer nem os votos")]
    public async Task Consultar_Eliminada_SemAutoriaNemVotos()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNoCurso.Eliminada, Parecer(cenario, cenario.Versao.Id));

        JsonElement resultado = JsonSerializer.SerializeToElement(await Unico(cenario), JsonSerializerOptions.Web);

        Campos(resultado).Should().BeEquivalentTo("publicacao", "participou", "cursos", "parecer", "responsavel", "prazoDeRecurso", "habilitacao");
        Campos(resultado.GetProperty("cursos")[0]).Should().BeEquivalentTo("opcao", "curso", "situacao", "modalidadeDaVaga");
        Campos(resultado.GetProperty("parecer")).Should().BeEquivalentTo("motivo", "itensDescumpridos", "texto");
        Campos(resultado.GetProperty("responsavel")).Should().BeEquivalentTo("banca", "unidade");
    }

    [Fact(DisplayName = "Um curso escolhido que a versão não tem é defeito")]
    public async Task Consultar_CursoAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        ResultadoDaPessoaNoCurso noCurso = cenario.NoCurso(SituacaoNoCurso.Classificada) with { OfertaCursoOrigemId = Guid.CreateVersion7() };
        cenario.CalculoDiz(Preliminar(cenario), [noCurso]);

        await ConferirODefeito(cenario, "o curso escolhido", noCurso.ModalidadeDaVagaCodigo!);
    }

    [Fact(DisplayName = "A vaga de uma modalidade que a oferta não tem é defeito, e a modalidade não vai à mensagem")]
    public async Task Consultar_ModalidadeAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        ResultadoDaPessoaNoCurso noCurso = cenario.NoCurso(SituacaoNoCurso.Classificada) with { ModalidadeDaVagaCodigo = "MODALIDADE_INEXISTENTE" };
        cenario.CalculoDiz(Preliminar(cenario), [noCurso]);

        await ConferirODefeito(cenario, "a modalidade da vaga", noCurso.ModalidadeDaVagaCodigo!);
    }

    [Fact(DisplayName = "O parecer de uma banca que a versão não tem é defeito")]
    public async Task Consultar_BancaAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        ParecerDaPessoaNaClassificacao parecer = Parecer(cenario, cenario.Versao.Id) with { BancaId = Guid.CreateVersion7() };
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNoCurso.Eliminada, parecer);

        await ConferirODefeito(cenario, "a banca do parecer", parecer.MotivoId.ToString());
    }

    [Fact(DisplayName = "O motivo que a versão não declara na fase da banca é defeito, sem decifrar o texto")]
    public async Task Consultar_MotivoDeOutraFase_Lanca()
    {
        CenarioDosResultados cenario = new();
        ParecerDaPessoaNaClassificacao parecer = Parecer(cenario, cenario.Versao.Id, BancaDaFaseDoResultado, FaseDaBancaDeOutraFase);
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNoCurso.Eliminada, parecer);

        await ConferirODefeito(cenario, "o motivo do parecer", parecer.MotivoId.ToString());
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase sem unidade responsável é defeito do documento publicado")]
    public async Task Consultar_FaseSemUnidade_Lanca()
    {
        CenarioDosResultados cenario = new();
        VersaoConfiguracao semUnidade = cenario.NovaVersao(c => EditalAjustadoNoTeste.SemUnidade(c, FaseDoResultado));
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNoCurso.ListaDeEspera);
        cenario.Processos.ObterVersaoVigenteAsync(cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(semUnidade);

        await ConferirODefeito(cenario, "a unidade responsável pela fase", "LISTA_DE_ESPERA");
    }

    private static AtoDoProcesso Preliminar(CenarioDosResultados cenario) =>
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);

    private static ResultadoDaPessoaNoCurso NaOferta(ConfiguracaoDistribuicaoVagas oferta) =>
        new(1, oferta.OfertaCursoOrigemId, SituacaoNoCurso.Classificada, oferta.Modalidades.First().Codigo);

    private static string NomeDoCurso(CenarioDosResultados cenario, int opcao)
    {
        ConfiguracaoDistribuicaoVagas oferta = cenario.Configuracao.Vagas.DistribuicaoVagas[opcao - 1];

        return OfertaDeCursoCertameDto.DaCopia(oferta.OfertaCursoOrigemId, oferta.OfertaCurso!).Nome;
    }

    private static ParecerDaPessoaNaClassificacao Parecer(
        CenarioDosResultados cenario, Guid versaoId, Guid? bancaId = null, string faseDoMotivo = FaseDoResultado) =>
        new(versaoId, bancaId ?? BancaDaFaseDoResultado, cenario.DeclararMotivo(faseDoMotivo), [ItemDescumprido], cenario.Cifrar(TextoDoParecer));

    private static async Task<ResultadoDaInscricaoDto> Unico(CenarioDosResultados cenario) =>
        (await cenario.Consultar()).Value!.Should().ContainSingle().Subject;

    private static IEnumerable<string> Campos(JsonElement objeto) => objeto.EnumerateObject().Select(static campo => campo.Name);

    private static async Task ConferirODefeito(CenarioDosResultados cenario, string dadoAusente, string dadoDaPessoa)
    {
        string mensagem = (await FluentActions.Awaiting(cenario.Consultar).Should().ThrowAsync<InvalidOperationException>()).Which.Message;

        mensagem.Should().Contain(dadoAusente)
            .And.NotContain(dadoDaPessoa)
            .And.NotContain(TextoDoParecer)
            .And.NotContain(PersonasDeTeste.FernandaDrumond.Valor)
            .And.NotContain(PersonasDeTeste.NomeFernandaDrumond);
    }
}

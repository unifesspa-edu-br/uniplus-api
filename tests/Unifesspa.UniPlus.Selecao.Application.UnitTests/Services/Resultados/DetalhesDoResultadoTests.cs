namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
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
        VagaNaClassificacao vaga = cenario.PrimeiraVaga(cenario.Versao.Id);
        cenario.CalculoDiz(ato, SituacaoNaClassificacao.Classificada, vaga);
        ModalidadeSelecionada modalidade = cenario.Configuracao.Vagas.DistribuicaoVagas[0].Modalidades.First();

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Vaga.Should().Be(new VagaDoResultadoDto(FisicaEmMaraba, new(modalidade.Codigo, modalidade.Nome)));
        resultado.Parecer.Should().BeNull();
    }

    [Fact(DisplayName = "Ofertas do mesmo curso em cidades ou turnos diferentes têm nomes diferentes")]
    public async Task Consultar_MesmoCursoEmOutraCidade_NomesDiferentes()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso preliminar = Preliminar(cenario);
        AtoDoProcesso definitivo = cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Definitivo, PublicadoEm.AddDays(5));
        ConfiguracaoDistribuicaoVagas[] engenhariasCivis = [.. cenario.Configuracao.Vagas.DistribuicaoVagas
            .Where(static oferta => oferta.OfertaCurso!.CursoNome == "Engenharia Civil")];
        cenario.CalculoDiz(preliminar, SituacaoNaClassificacao.Classificada, Vaga(cenario, engenhariasCivis[0]));
        cenario.CalculoDiz(definitivo, SituacaoNaClassificacao.Classificada, Vaga(cenario, engenhariasCivis[1]));

        IEnumerable<string> cursos = (await cenario.Consultar()).Value!.Select(static resultado => resultado.Vaga!.Curso);

        cursos.Should().HaveCount(2).And.OnlyHaveUniqueItems()
            .And.OnlyContain(static curso => curso.StartsWith("Engenharia Civil (Bacharelado) — ", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "A inscrição classificada sem vaga informada é defeito")]
    public async Task Consultar_ClassificadaSemVaga_Lanca()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, SituacaoNaClassificacao.Classificada);

        await ConferirODefeito(cenario, $"ato {ato.Id} não traz a vaga", cenario.Inscricao.Id.ToString());
    }

    [Fact(DisplayName = "A inscrição eliminada mostra o motivo, os itens descumpridos e o texto decifrado, sem vaga")]
    public async Task Consultar_Eliminada_MotivoItensETexto()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(
            ato, SituacaoNaClassificacao.Eliminada, cenario.PrimeiraVaga(cenario.Versao.Id), Parecer(cenario, cenario.Versao.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Vaga.Should().BeNull();
        resultado.Parecer!.Motivo.Should().Be(new MotivoDoParecerDto("NOTA_ABAIXO_DA_MINIMA", "Nota abaixo da mínima exigida."));
        resultado.Parecer.ItensDescumpridos.Should().Equal(ItemDescumprido);
        resultado.Parecer.Texto.Should().Be(TextoDoParecer);
    }

    [Fact(DisplayName = "O parecer sem texto complementar não chama o cifrador")]
    public async Task Consultar_ParecerSemTexto_TextoNulo()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(
            ato, SituacaoNaClassificacao.Eliminada, parecer: Parecer(cenario, cenario.Versao.Id) with { TextoComplementar = null });

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Parecer!.Texto.Should().BeNull();
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "A lista de espera e quem não participou não têm vaga, e a responsável é a unidade da fase do item")]
    [InlineData(SituacaoNaClassificacao.ListaDeEspera, "LISTA_DE_ESPERA")]
    [InlineData(SituacaoNaClassificacao.NaoParticipou, "NAO_PARTICIPOU")]
    public async Task Consultar_SemClassificacao_SemVaga(SituacaoNaClassificacao situacao, string codigo)
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        cenario.CalculoDiz(ato, situacao, cenario.PrimeiraVaga(cenario.Versao.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        (resultado.Situacao!.Codigo, resultado.Vaga, resultado.Parecer).Should().Be((codigo, null, null));
        resultado.Responsavel!.Banca.Should().BeNull();
        resultado.Responsavel.Unidade.Sigla.Should().Be("CEPS");
    }

    [Fact(DisplayName = "Com parecer, a banca e a unidade são as da fase da banca, na versão do parecer")]
    public async Task Consultar_ParecerDeBancaDeOutraFase_BancaEUnidadeDela()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        VersaoConfiguracao doParecer = cenario.NovaVersao(c => EditalAjustadoNoTeste.ComUnidadeRenomeada(c, FaseDaBancaDeOutraFase));
        cenario.CalculoDiz(
            ato, SituacaoNaClassificacao.Eliminada, parecer: Parecer(cenario, doParecer.Id, BancaDeOutraFase, FaseDaBancaDeOutraFase));

        ResponsavelPeloResultadoDto responsavel = (await Unico(cenario)).Responsavel!;

        responsavel.Banca.Should().Be(new BancaResponsavelPeloResultadoDto("BANCA_IMPORTACAO_NOTAS_INEP", "Banca de importação das notas do INEP"));
        responsavel.Unidade.Sigla.Should().Be("CTIC");
    }

    [Fact(DisplayName = "A vaga e o parecer são nomeados cada um pela versão que o cálculo cita")]
    public async Task Consultar_VagaEParecerEmVersoesDiferentes_CadaUmPelaSua()
    {
        CenarioDosResultados cenario = new();
        AtoDoProcesso ato = Preliminar(cenario);
        VersaoConfiguracao daVaga = cenario.NovaVersao();
        VersaoConfiguracao doParecer = cenario.NovaVersao(EditalAjustadoNoTeste.SemOfertas);
        cenario.CalculoDiz(
            ato, SituacaoNaClassificacao.Classificada, cenario.PrimeiraVaga(daVaga.Id), Parecer(cenario, doParecer.Id));

        ResultadoDaInscricaoDto resultado = await Unico(cenario);

        resultado.Vaga!.Curso.Should().Be(FisicaEmMaraba);
        resultado.Parecer.Should().NotBeNull();
        await cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(cenario.ProcessoId, daVaga.Id, Arg.Any<CancellationToken>());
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
        cenario.CalculoDiz(preliminar, SituacaoNaClassificacao.Classificada, cenario.PrimeiraVaga(cenario.Versao.Id), parecer);
        cenario.CalculoDiz(definitivo, SituacaoNaClassificacao.Classificada, cenario.PrimeiraVaga(citada.Id), parecer);

        (await cenario.Consultar()).Value.Should().HaveCount(2);

        await cenario.Processos.Received(1).ObterVersaoDoProcessoAsync(cenario.ProcessoId, citada.Id, Arg.Any<CancellationToken>());
        await cenario.Processos.DidNotReceive().ObterVersaoDoProcessoAsync(cenario.ProcessoId, cenario.Versao.Id, Arg.Any<CancellationToken>());
        await cenario.Motivos.Received(1).ListarDaVersaoPublicadaAsync(cenario.ProcessoId, citada.NumeroVersao, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A resposta não traz quem deu o parecer nem os votos")]
    public async Task Consultar_Eliminada_SemAutoriaNemVotos()
    {
        CenarioDosResultados cenario = new();
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.Eliminada, parecer: Parecer(cenario, cenario.Versao.Id));

        JsonElement resultado = JsonSerializer.SerializeToElement(await Unico(cenario), JsonSerializerOptions.Web);

        Campos(resultado).Should().BeEquivalentTo("publicacao", "situacao", "vaga", "parecer", "responsavel", "prazoDeRecurso");
        Campos(resultado.GetProperty("parecer")).Should().BeEquivalentTo("motivo", "itensDescumpridos", "texto");
        Campos(resultado.GetProperty("responsavel")).Should().BeEquivalentTo("banca", "unidade");
    }

    [Fact(DisplayName = "A vaga de um curso que a versão não tem é defeito")]
    public async Task Consultar_CursoAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        VagaNaClassificacao vaga = cenario.PrimeiraVaga(cenario.Versao.Id) with { OfertaCursoOrigemId = Guid.CreateVersion7() };
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.Classificada, vaga);

        await ConferirODefeito(cenario, "o curso da vaga", vaga.ModalidadeCodigo);
    }

    [Fact(DisplayName = "A vaga de uma modalidade que a oferta não tem é defeito, e a modalidade não vai à mensagem")]
    public async Task Consultar_ModalidadeAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        VagaNaClassificacao vaga = cenario.PrimeiraVaga(cenario.Versao.Id) with { ModalidadeCodigo = "MODALIDADE_INEXISTENTE" };
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.Classificada, vaga);

        await ConferirODefeito(cenario, "a modalidade da vaga", vaga.ModalidadeCodigo);
    }

    [Fact(DisplayName = "O parecer de uma banca que a versão não tem é defeito")]
    public async Task Consultar_BancaAusente_Lanca()
    {
        CenarioDosResultados cenario = new();
        ParecerDaPessoaNaClassificacao parecer = Parecer(cenario, cenario.Versao.Id) with { BancaId = Guid.CreateVersion7() };
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.Eliminada, parecer: parecer);

        await ConferirODefeito(cenario, "a banca do parecer", parecer.MotivoId.ToString());
    }

    [Fact(DisplayName = "O motivo que a versão não declara na fase da banca é defeito, sem decifrar o texto")]
    public async Task Consultar_MotivoDeOutraFase_Lanca()
    {
        CenarioDosResultados cenario = new();
        ParecerDaPessoaNaClassificacao parecer = Parecer(cenario, cenario.Versao.Id, BancaDaFaseDoResultado, FaseDaBancaDeOutraFase);
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.Eliminada, parecer: parecer);

        await ConferirODefeito(cenario, "o motivo do parecer", parecer.MotivoId.ToString());
        cenario.Cifrador.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase sem unidade responsável é defeito do documento publicado")]
    public async Task Consultar_FaseSemUnidade_Lanca()
    {
        CenarioDosResultados cenario = new();
        VersaoConfiguracao semUnidade = cenario.NovaVersao(c => EditalAjustadoNoTeste.SemUnidade(c, FaseDoResultado));
        cenario.CalculoDiz(Preliminar(cenario), SituacaoNaClassificacao.ListaDeEspera);
        cenario.Processos.ObterVersaoVigenteAsync(cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(semUnidade);

        await ConferirODefeito(cenario, "a unidade responsável pela fase", "LISTA_DE_ESPERA");
    }

    private static AtoDoProcesso Preliminar(CenarioDosResultados cenario) =>
        cenario.Publicar(Classificacao, PapelDaPublicacaoPrevista.Preliminar, PublicadoEm);

    private static VagaNaClassificacao Vaga(CenarioDosResultados cenario, ConfiguracaoDistribuicaoVagas oferta) =>
        new(cenario.Versao.Id, oferta.OfertaCursoOrigemId, oferta.Modalidades.First().Codigo);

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

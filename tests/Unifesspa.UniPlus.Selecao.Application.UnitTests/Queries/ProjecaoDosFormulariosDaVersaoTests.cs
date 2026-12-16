namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.FormulariosDaInscricaoDeTeste;

/// <summary>
/// A projeção dos formulários de uma versão já resolvida: por código, e os da inscrição de uma vez só, a partir
/// do mesmo congelado.
/// </summary>
public sealed class ProjecaoDosFormulariosDaVersaoTests
{
    private static readonly IReadOnlyList<FormularioDaVersao> DoisObrigatorios =
    [
        new(FormularioDeTeste.CodigoDaInscricao, Obrigatorio: true),
        new("COMPLEMENTO_DA_INSCRICAO", Obrigatorio: true),
    ];

    [Fact]
    public void Projetar_VersaoPublicada_ResolvePrazoComPeriodoDaFase()
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, Guid faseId) = MontarVersaoComFormularioDeInscricao();
        FaseCronograma fase = envelope.Configuracao.Cronograma.CronogramaFases.Single(f => f.Id == faseId);
        DateTimeOffset inicio = fase.Inicio!.Value.AddHours(1);
        envelope.Configuracao.Coleta.Formularios.Single().DeclararPrazoDeEnvio(new(inicio, null));
        Result<FormularioApresentadoDoProcessoDto?> resultado = ProjecaoDoFormularioDaVersao.Projetar(versao, CodigoDoFormulario.Criar(FormularioDeTeste.CodigoDaInscricao).Value!, RegistroReidratando(envelope), null);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.PrazoDeEnvio.Inicio.Should().Be(inicio);
        resultado.Value.PrazoDeEnvio.Fim.Should().Be(fase.Fim);
    }

    [Fact(DisplayName = "A projeção do código que a versão não declara é sucesso sem formulário, não falha")]
    public void Projetar_VersaoSemOFormularioDoCodigo_SucessoSemFormulario()
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(
            formularios: [new FormularioDaVersao("SOLICITACAO_DE_ISENCAO", Obrigatorio: false)]);

        Result<FormularioApresentadoDoProcessoDto?> projetado = ProjecaoDoFormularioDaVersao.Projetar(
            versao, CodigoDoFormulario.Criar(FormularioDeTeste.CodigoDaInscricao).Value!, RegistroReidratando(envelope), acervoDaComprovacao: null);

        projetado.IsSuccess.Should().BeTrue(projetado.Error?.Message);
        projetado.Value.Should().BeNull();
    }

    [Theory(DisplayName = "A projeção por código devolve o formulário de qualquer código que a versão declara")]
    [InlineData("INSCRICAO")]
    [InlineData("COMPLEMENTO_DA_INSCRICAO")]
    public void Projetar_CodigoDeclaradoNaVersao_DevolveOFormulario(string codigo)
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(formularios: DoisObrigatorios);

        Result<FormularioApresentadoDoProcessoDto?> projetado = ProjecaoDoFormularioDaVersao.Projetar(
            versao, CodigoDoFormulario.Criar(codigo).Value!, RegistroReidratando(envelope), acervoDaComprovacao: null);

        projetado.Value!.Codigo.Should().Be(codigo);
    }

    [Fact(DisplayName = "Os formulários da inscrição saem todos de uma vez, na ordem da versão publicada")]
    public void ProjetarDaInscricao_DoisObrigatorios_DevolveOsDois()
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(formularios: DoisObrigatorios);

        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> projetados =
            ProjecaoDoFormularioDaVersao.ProjetarDaInscricao(versao, RegistroReidratando(envelope));

        projetados.IsSuccess.Should().BeTrue(projetados.Error?.Message);
        projetados.Value!.Select(static f => f.Codigo).Should().Equal(FormularioDeTeste.CodigoDaInscricao, "COMPLEMENTO_DA_INSCRICAO");
    }

    [Theory]
    [InlineData("RECURSO_RESULTADO", "INSCRICAO")]
    [InlineData("INSCRICAO", "RECURSO_RESULTADO")]
    public void ProjetarDaInscricao_OrdemPublicada_PreservaOrdemEExcluiFacultativo(string primeiro, string segundo)
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(
            formularios: [new(primeiro, true), new("FACULTATIVO", false), new(segundo, true)]);

        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> resultado =
            ProjecaoDoFormularioDaVersao.ProjetarDaInscricao(versao, RegistroReidratando(envelope));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Select(static f => f.Codigo).Should().Equal(primeiro, segundo);
    }

    [Fact]
    public void NaOrdemDaVersao_ObrigatoriosEFacultativo_PreservaOrdemDosSelecionados()
    {
        (_, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(
            formularios: [new("RECURSO_RESULTADO", true), new("FACULTATIVO", false), new("INSCRICAO", true)]);

        FormulariosDaInscricaoNaVersao.NaOrdemDaVersao(envelope.Configuracao)
            .Select(static f => f.Codigo.Valor).Should().Equal("RECURSO_RESULTADO", "INSCRICAO");
        FormulariosDaInscricaoNaVersao.De(envelope.Configuracao)
            .Select(static f => f.Codigo.Valor).Should().Equal("INSCRICAO", "RECURSO_RESULTADO");
    }

    [Fact]
    public void OrdemDaVersao_ConsumidoresDeDados_ConservamAOrdemDeCodigo()
    {
        EnvelopeReidratado envelope = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new("RECURSO_RESULTADO", true, ["ESCOLA"], ["TERMO_RECURSO"]),
            new("INSCRICAO", true, ["NOME"], ["TERMO_INSCRICAO"]));

        DadosDaVersao.De(envelope).TitulosDasSecoes["DADOS"].Should().Be("Dados do formulário INSCRICAO");
        ContextoDaVersaoFixadaResolver.Admitidas(envelope.Configuracao).Termos.Keys
            .Select(static termo => termo.FormularioCodigo).Should().Equal("INSCRICAO", "RECURSO_RESULTADO");
    }

    [Fact(DisplayName = "Versão sem formulário de inscrição projeta lista vazia, não falha")]
    public void ProjetarDaInscricao_SemFormularioDeInscricao_ListaVazia()
    {
        (VersaoConfiguracao versao, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(
            formularios: [new FormularioDaVersao("SOLICITACAO_DE_ISENCAO", Obrigatorio: false)]);

        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> projetados =
            ProjecaoDoFormularioDaVersao.ProjetarDaInscricao(versao, RegistroReidratando(envelope));

        projetados.IsSuccess.Should().BeTrue(projetados.Error?.Message);
        projetados.Value.Should().BeEmpty();
    }

    [Fact(DisplayName = "Documento congelado ilegível falha a projeção da inscrição, sem lista parcial")]
    public void ProjetarDaInscricao_CongeladoIlegivel_FalhaSemLista()
    {
        (_, EnvelopeReidratado envelope, _) = MontarVersaoComFormularioDeInscricao(formularios: DoisObrigatorios);
        VersaoConfiguracao ilegivel = VersaoComDocumento("isto não é um documento");

        Result<IReadOnlyList<FormularioApresentadoDoProcessoDto>> projetados =
            ProjecaoDoFormularioDaVersao.ProjetarDaInscricao(ilegivel, RegistroReidratando(envelope));

        projetados.IsFailure.Should().BeTrue();
        projetados.Error!.Code.Should().Be("Snapshot.VigenteAusente");
        projetados.Value.Should().BeNull();
    }


}

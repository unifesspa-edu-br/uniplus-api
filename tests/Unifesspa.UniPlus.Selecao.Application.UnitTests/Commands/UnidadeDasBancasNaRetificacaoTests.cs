namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// A retificação inclui, troca ou retira a unidade que cuida das bancas da etapa enquanto a fase dela não começou; depois, recusa. A
/// unidade é conferida de novo no cadastro antes de a versão ser gravada.
/// </summary>
public sealed class UnidadeDasBancasNaRetificacaoTests
{
    private const string Campo = "/etapas/0/unidadeDasBancasCodigo";
    private const string Base = """{"cronograma":{"fases":[{"chave":"fase","inicio":"2026-01-01T00:00:00Z","fim":"2026-01-31T00:00:00Z"}]},"etapas":[{"chave":"etapa","faseChave":"fase"}]}""";

    private static readonly UnidadeResponsavelSnapshot Cga = new(CenarioDoRascunho.Cga.Id, CenarioDoRascunho.Cga.Codigo, CenarioDoRascunho.Cga.Sigla, CenarioDoRascunho.Cga.Nome);
    private static readonly UnidadeResponsavelSnapshot Ceps = new(CenarioDoRascunho.Ceps.Id, CenarioDoRascunho.Ceps.Codigo, CenarioDoRascunho.Ceps.Sigla, CenarioDoRascunho.Ceps.Nome);

    [Theory]
    [InlineData(null, "CGA")]
    [InlineData("CGA", "CEPS")]
    [InlineData("CGA", null)]
    public async Task Retificar_FaseNaoIniciada_IncluiTrocaOuRetira(string? antes, string? depois)
    {
        CenarioDeRetificacaoPublicada cenario = Cenario(antes);
        Guid id = cenario.Processo.Etapas.Single().Id;

        (Result resposta, _) = await RetificarAsync(cenario, Documento(antes), Documento(depois));

        resposta.IsSuccess.Should().BeTrue(string.Join(", ", resposta.Errors.Select(e => $"{e.Field}: {e.Error.Message}")));
        EtapaProcesso gravada = cenario.EntradaCanonicalizada!.Processo.Etapas.Single();
        gravada.Id.Should().Be(id);
        gravada.UnidadeDasBancas.Should().Be(Unidade(depois));
    }

    [Fact]
    public async Task Retificar_SegundaRetificacaoDeOutroCampo_PreservaAUnidade()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("CGA");

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        cenario.EntradaCanonicalizada!.Processo.Etapas.Single().UnidadeDasBancas.Should().Be(Cga);
    }

    [Fact]
    public async Task Retificar_SoNomeESiglaDiferentesNoArquivo_NaoContaComoMudanca()
    {
        CenarioDeRetificacaoPublicada cenario = ComFaseIniciada(Cenario("CGA"));
        JsonObject enviado = Documento("CGA");
        enviado["etapas"]![0]!["unidadeDasBancasNome"] = "Outro nome";
        enviado["etapas"]![0]!["unidadeDasBancasSigla"] = "OUTRA";

        (Result resposta, _) = await RetificarAsync(cenario, Documento("CGA"), enviado);

        resposta.Errors.Should().NotContain(e => e.Field != null && e.Field.StartsWith("/etapas/0/unidadeDasBancas", StringComparison.Ordinal));
        cenario.Processo.Etapas.Single().UnidadeDasBancas.Should().Be(Cga);
    }

    [Theory]
    [InlineData(null, "CGA")]
    [InlineData("CGA", "CEPS")]
    [InlineData("CGA", null)]
    public async Task Retificar_FaseEmAndamento_RecusaSemGravar(string? antes, string? depois)
    {
        CenarioDeRetificacaoPublicada cenario = ComFaseIniciada(Cenario(antes));

        (Result resposta, _) = await RetificarAsync(cenario, Documento(antes), Documento(depois));

        resposta.Errors.Should().Contain(e => e.Field == Campo && e.Error.Code == RetificacaoErrorCodes.FaseEmAndamentoAlterada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_FaseConcluida_RecusaSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("CGA");
        cenario.ComCronogramaPublicado([FaseSemDefinitivo(cenario.Processo.CronogramaFases.Single())]);
        cenario.Servicos.ComRelogio(new FakeTimeProvider(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero)));
        ComFaseIniciada(cenario);

        (Result resposta, _) = await RetificarAsync(cenario, Documento("CGA"), Documento("CEPS"));

        resposta.Errors.Should().Contain(e => e.Field == Campo && e.Error.Code == RetificacaoErrorCodes.FaseConcluidaAlterada);
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_UnidadeInexistente_RecusaUmaVezSemGravar()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("CGA");

        (Result resposta, _) = await RetificarAsync(cenario, Documento("CGA"), Documento("AUSENTE"));

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((Campo, EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada));
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_UnidadeInexistenteEFaseIniciada_ApresentaAsDuasRecusas()
    {
        CenarioDeRetificacaoPublicada cenario = ComFaseIniciada(Cenario("CGA"));

        (Result resposta, _) = await RetificarAsync(cenario, Documento("CGA"), Documento("AUSENTE"));

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().BeEquivalentTo(new[]
        {
            (Campo, EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada),
            (Campo, RetificacaoErrorCodes.FaseEmAndamentoAlterada),
        });
        await cenario.Servicos.NadaFoiGravadoAsync();
    }

    [Fact]
    public async Task Retificar_UnidadeMantidaQueSaiuDoCadastro_RecusaJuntoComADaFase()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("CGA");
        cenario.ComUnidadesVivas();

        (Result resposta, IEnumerable<object> eventos) = await cenario.RetificarAsync();

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/unidadeResponsavelCodigo", "FaseCronograma.UnidadeResponsavelNaoEncontrada"),
            (Campo, EtapaProcessoErrorCodes.UnidadeDasBancasNaoEncontrada));
        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task Retificar_UnidadeRenomeadaNoCadastro_GravaONomeAtual()
    {
        CenarioDeRetificacaoPublicada cenario = Cenario("CGA");
        UnidadeResponsavelSnapshot renomeada = new(Cga.OrigemId, "CGA_NOVA", "CGAN", "Nome atual");
        cenario.ComUnidadesVivas(UnidadesDeTeste.Ceps, renomeada);

        (Result resposta, _) = await cenario.RetificarAsync();

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        cenario.EntradaCanonicalizada!.Processo.Etapas.Single().UnidadeDasBancas.Should().Be(renomeada);
    }

    private static UnidadeResponsavelSnapshot? Unidade(string? codigo) => codigo switch { "CGA" => Cga, "CEPS" => Ceps, _ => null };

    private static CenarioDeRetificacaoPublicada Cenario(string? unidade)
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.Processo.Etapas.Single().DefinirUnidadeDasBancas(Unidade(unidade));
        cenario.ComConfiguracaoPublicadaDoProcesso();
        cenario.ComUnidadesVivas(UnidadesDeTeste.Ceps, Cga, Ceps);
        return cenario;
    }

    private static CenarioDeRetificacaoPublicada ComFaseIniciada(CenarioDeRetificacaoPublicada cenario)
    {
        FaseCronograma fase = cenario.Processo.CronogramaFases.Single();
        cenario.Servicos.LeitorDeFasesIniciadas.ObterAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new FasesIniciadas([new(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]));
        return cenario;
    }

    private static FaseCronograma FaseSemDefinitivo(FaseCronograma original) => FaseCronograma.Criar(original.Chave,
        OrigensDoTipoDeFaseDeTeste.Da(original.TipoFaseOrigemId, original.Codigo, original.OrigemData, original.AgrupaEtapas, original.PermitePedidoDeReenvio, original.ColetaInscricao, original.ColetaSolicitacaoIsencao),
        new(original.Ordem, original.Inicio, original.Fim, original.UnidadeResponsavel), new([], null), []).Value!;

    private static JsonObject Documento(string? unidade)
    {
        JsonObject documento = JsonNode.Parse(Base)!.AsObject();
        if (unidade is not null) documento["etapas"]![0]!["unidadeDasBancasCodigo"] = unidade;
        return documento;
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> RetificarAsync(CenarioDeRetificacaoPublicada cenario, JsonObject anterior, JsonObject enviado)
    {
        IEsquemaDoDocumentoDaConfiguracao esquema = Substitute.For<IEsquemaDoDocumentoDaConfiguracao>();
        esquema.Forma.Returns(new EsquemaDoDocumentoDaConfiguracao().Forma);
        esquema.Avaliar(Arg.Any<JsonObject>()).Returns([]);
        RetificarProcessoSeletivoCommand comando = new(cenario.Processo.Id, PrecondicaoIfMatch.Curinga, enviado.ToJsonString(), "Retificação",
            new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null), NovoAto());
        return cenario.Servicos.RetificarAsync(comando, esquema, anterior);
    }
}

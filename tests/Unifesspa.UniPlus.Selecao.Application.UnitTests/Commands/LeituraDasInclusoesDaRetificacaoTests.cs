namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDasInclusoesDaRetificacaoTests
{
    private static readonly InstanteDoComando Instante = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateOnly(2026, 1, 1));

    [Fact]
    public void NasInclusoes_MotivoNovoEmFaseExistente_ConsultaSomenteONovo()
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        string chave = configuracao.Cronograma.CronogramaFases.Single().Chave.Valor;
        MotivoNoDocumento anterior = new(0, chave, null, "TIPO", "ANTERIOR", null);
        MotivoNoDocumento novo = new(1, chave, null, "TIPO", "NOVO", "Justificativa");
        DeclaracoesDoDocumento documento = Documento() with { MotivosDeDecisao = [anterior, novo] };
        CodigosCitadosNoDocumento.NasInclusoes(documento, configuracao, publicados: [anterior]).Motivos
            .Should().Equal(("NOVO", "TIPO"));
    }

    [Fact]
    public async Task LerAsync_SemPartesNovas_NaoConsultaSeusCadastros()
    {
        CenarioDoRascunho cenario = new();
        ConfiguracaoDeclarada configuracao = Configuracao();
        DeclaracoesDoDocumento documento = Documento(Fase(configuracao.Cronograma.CronogramaFases.Single().Chave.Valor, "MANTIDA", "CEPS"));
        CodigosCitadosPorCadastro codigos = CodigosCitadosNoDocumento.NasInclusoes(documento, configuracao);
        codigos.TiposFase.Should().BeEmpty();
        codigos.Unidades.Should().BeEmpty();
        codigos.TiposDeEtapa.Should().BeEmpty();
        (await LerAsync(cenario, documento, configuracao)).Inclusoes.Fases.Should().BeEmpty();
        await cenario.TiposFase.DidNotReceiveWithAnyArgs().ListarVivasPorCodigosAsync(default!, default);
        await cenario.Unidades.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
        await cenario.TiposDeEtapa.DidNotReceiveWithAnyArgs().ListarAtivosPorCodigosAsync(default!, default);
    }

    [Fact]
    public async Task LerAsync_FaseNova_ConsultaTipoEUnidadeUmaVez()
    {
        CenarioDoRascunho cenario = new();
        await LerAsync(cenario, Documento(Fase("nova", "TIPO_NOVO", "CEPS")), Configuracao());
        await cenario.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "TIPO_NOVO" })), Arg.Any<CancellationToken>());
        await cenario.Unidades.Received(1).ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "CEPS" })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void NasInclusoes_CondicaoDaEtapaNova_CitaDadoDoCatalogo()
    {
        EtapaNoDocumento etapa = Etapa("nova", "TIPO_ETAPA") with
        {
            CondicaoDoPublico = [[new("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC"))]],
        };
        DeclaracoesDoDocumento documento = Documento() with { Etapas = [etapa] };

        CodigosCitadosNoDocumento.NasInclusoes(documento, Configuracao()).DadosDoCandidato.Should().Equal("MODALIDADE");
    }

    [Fact]
    public async Task LerAsync_EtapaNova_ConsultaTipoUmaVez()
    {
        CenarioDoRascunho cenario = new();
        DeclaracoesDoDocumento documento = Documento() with { Etapas = [Etapa("nova", "TIPO_ETAPA")] };
        await LerAsync(cenario, documento, Configuracao());
        await cenario.TiposDeEtapa.Received(1).ListarAtivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "TIPO_ETAPA" })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_FaseMantidaENova_ConsultaSomenteCodigoNovo()
    {
        CenarioDoRascunho cenario = new();
        ConfiguracaoDeclarada configuracao = Configuracao();
        string chave = configuracao.Cronograma.CronogramaFases.Single().Chave.Valor;
        await LerAsync(cenario, Documento(Fase(chave, "MANTIDA", "CEPS"), Fase("nova", "NOVA", "CGA")), configuracao);
        await cenario.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "NOVA" })), Arg.Any<CancellationToken>());
        await cenario.Unidades.Received(1).ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "CGA" })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_ExigenciasEPartesNovas_ConsultaCadaCadastroUmaVez()
    {
        CenarioDoRascunho cenario = new();
        DeclaracoesDoDocumento documento = Documento(Fase("nova", "COMUM", null), Fase("outra", "COMUM", null)) with
        { Exigencias = new([new(0, "documento", "COMUM", null, null, null), new(1, "outro", "COMUM", null, null, null)], []) };
        await LerAsync(cenario, documento, Configuracao());
        await cenario.TiposFase.Received(1).ListarVivasPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "COMUM" })), Arg.Any<CancellationToken>());
        await cenario.TiposDeDocumento.Received(1).ListarVivosPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(c => c.SequenceEqual(new[] { "COMUM" })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_BancaNovaNaFase_ConsultaCodigosEDevolveRecusas()
    {
        CenarioDoRascunho cenario = new();
        CadastrosDasVagasDoRascunhoDeTeste.CadastrarModalidades(cenario, [CadastrosVivos.Modalidade("AC")]);
        ConfiguracaoDeclarada configuracao = Configuracao();
        string chave = configuracao.Cronograma.CronogramaFases.Single().Chave.Valor;
        FaseNoDocumento fase = Fase(chave, "MANTIDA", null) with
        { Bancas = [new(0, "nova", "TIPO_NOVO", ["CATEGORIA_NOVA"], null, ModalidadesDaConvocacao: ["AC"])] };
        InclusoesDaRetificacaoLidas lidas = await LerAsync(cenario, Documento(fase), configuracao);
        lidas.Inclusoes.BancasIncluidas!.Origem.PartesRecusadas.Should().HaveCount(2);
        CodigosCitadosNoDocumento.NasInclusoes(Documento(fase), configuracao).TiposDeBanca.Should().Equal("TIPO_NOVO");
        CodigosCitadosNoDocumento.NasInclusoes(Documento(fase), configuracao).CategoriasDeDocumento.Should().Equal("CATEGORIA_NOVA");
    }

    private static ConfiguracaoDeclarada Configuracao() => PublicacaoDeTeste.NovoProcessoConforme().Declaracao();

    private static DeclaracoesDoDocumento Documento(params FaseNoDocumento[] fases) => new(new(null, null, null, null, null, null, null), fases);

    private static FaseNoDocumento Fase(string chave, string tipo, string? unidade) =>
        new(0, chave, new(tipo, unidade), new(null, null), new([], null, null), [], null);

    private static EtapaNoDocumento Etapa(string chave, string tipo) =>
        new(0, chave, new(null, tipo, null, null, null, null), new(null, null, null, null, [], []), new(null, null), []);

    private static async Task<InclusoesDaRetificacaoLidas> LerAsync(CenarioDoRascunho cenario, DeclaracoesDoDocumento documento, ConfiguracaoDeclarada configuracao)
    {
        Result<InclusoesDaRetificacaoLidas> resultado = await new LeituraDasInclusoesDaRetificacao(cenario.CadastrosCitados)
            .LerAsync(documento, configuracao, Instante, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }
}

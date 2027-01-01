namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class ConferenciaDaSituacaoDaListaTests
{
    [Fact]
    public async Task ConferirNoPedido_ConfiguracaoMudou_RecusaAntesDaSituacao()
    {
        CenarioDoResultadoDaChamada cenario = new() { Agora = Publicacao.AddDays(1) };
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaLocalizada localizada = await LocalizadaAsync(cenario, fase, cenario.Chamar(versao));
        cenario.Publicar(new(FaseDeHabilitacao(fase.TipoFaseOrigemId)) { VigenteAPartirDe = cenario.Agora.AddMinutes(1) });

        Result<SituacaoConferidaDaLista> resultado = await Situacao(cenario).ConferirNoPedidoAsync(
            localizada, cenario.Agora.AddMinutes(2), CancellationToken.None);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact]
    public async Task ConferirNoPedido_EnvioAbertoESemAssinante_DevolveAsDuasRecusas()
    {
        CenarioDoResultadoDaChamada cenario = new() { Agora = Publicacao.AddDays(1) };
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaLocalizada localizada = await LocalizadaAsync(cenario, fase, cenario.Chamar(versao));

        Result<SituacaoConferidaDaLista> resultado = await Situacao(cenario).ConferirNoPedidoAsync(
            localizada, cenario.Agora, CancellationToken.None);

        resultado.Errors.Select(static erro => erro.Error.Code).Should()
            .Equal(ResultadoDaChamadaErrorCodes.EnvioEmAberto, ConferenciaDosAssinantesNaEmissao.SemLista.Error.Code);
        resultado.Errors.Should().HaveCount(2);
    }

    [Fact]
    public async Task ConferirNoPedido_AvaliacaoPendenteESemAssinante_DevolveAsDuasRecusas()
    {
        (CenarioDoResultadoDaChamada cenario, ChamadaLocalizada localizada) = await AvaliacaoPendenteSemAssinantesAsync();

        Result<SituacaoConferidaDaLista> resultado = await Situacao(cenario).ConferirNoPedidoAsync(
            localizada, cenario.Agora, CancellationToken.None);

        resultado.Errors.Select(static erro => erro.Error.Code).Should()
            .Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente, ConferenciaDosAssinantesNaEmissao.SemLista.Error.Code);
        resultado.Errors.Should().HaveCount(2);
    }

    [Fact]
    public async Task ConferirNoPedido_TudoCerto_AceitaEDevolveAVersaoVigente()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma fase = FaseDeHabilitacaoComAssinantes("conta-ficticia");
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaLocalizada localizada = await LocalizadaAsync(cenario, fase, cenario.Chamar(versao));

        Result<SituacaoConferidaDaLista> resultado = await Situacao(cenario, CadastroComConta("conta-ficticia"))
            .ConferirNoPedidoAsync(localizada, cenario.Agora, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.VersaoConfiguracaoId.Should().Be(versao.Id);
    }

    private static async Task<ChamadaLocalizada> LocalizadaAsync(
        CenarioDoResultadoDaChamada cenario, FaseCronograma fase, ChamadaPublicadaView chamada)
    {
        string item = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single()).Chave;
        return (await cenario.Localizacao().LocalizarPeloItemAsync(
            cenario.ProcessoId, chamada.ChamadaId, item, cenario.Agora, CancellationToken.None)).Value!;
    }

    private static async Task<(CenarioDoResultadoDaChamada Cenario, ChamadaLocalizada Localizada)> AvaliacaoPendenteSemAssinantesAsync()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma fase = FaseComBancas(BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental));
        VersaoConfiguracao versao = cenario.Publicar(new(fase) { Formularios = [FormularioComFim(fase, FimDoEnvio)] });
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        ConvocacaoView convocado = cenario.Convocar(chamada);
        cenario.Enviar(convocado.InscricaoId, convocado.Id);
        cenario.Encaminhar(convocado, fase.BancasRequeridas.Single().Id);
        return (cenario, await LocalizadaAsync(cenario, fase, chamada));
    }

    private static LeituraDosAssinantesDaConfiguracao CadastroComConta(string codigo)
    {
        IAssinanteReader pessoas = Substitute.For<IAssinanteReader>();
        pessoas.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView(codigo, "Pessoa fictícia", UnidadesDeTeste.Cga.OrigemId, true, true)]);
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        unidades.ObterPorIdSemCacheAsync(UnidadesDeTeste.Cga.OrigemId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeView(UnidadesDeTeste.Cga.OrigemId, "CGA", "CGA", "cga", "Unidade de teste", null, "ADMINISTRATIVA", false, null));
        return new(pessoas, unidades);
    }

    private static ConferenciaDaSituacaoDaLista Situacao(
        CenarioDoResultadoDaChamada cenario, LeituraDosAssinantesDaConfiguracao? cadastro = null)
    {
        LeituraDaListaDaChamada leitura = new(cenario.Localizacao(), cenario.ConferenciaDosImpedimentos(), null!,
            cenario.Vigentes, null!, cenario.Fusos, NullLogger<OrigemDaListaDaChamada>.Instance);
        ConferenciaDosAssinantesDoResultado assinantes = new(cadastro ?? new LeituraDosAssinantesDaConfiguracao(null!, null!));
        return new(cenario.Vigentes, leitura, assinantes);
    }
}

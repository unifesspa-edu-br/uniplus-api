namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoResultadoDaChamada;

public sealed class OrigemDaListaDaChamadaTests
{
    [Fact]
    public async Task Reconferir_ComEnvioAbertoESemAssinantes_DevolveAsRecusas()
    {
        CenarioDoResultadoDaChamada cenario = new() { Agora = Publicacao.AddDays(1) };
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        PedidoConferido pedido = Pedido(cenario, fase, versao, chamada);
        IOrigemDoDocumento origem = Origem(cenario);

        Result<AssinantesDaEmissao> resultado = await origem.ReconferirAsync(pedido, cenario.Agora, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Select(static recusa => recusa.Error.Code).Should().Equal(
            ResultadoDaChamadaErrorCodes.EnvioEmAberto, ConferenciaDosAssinantesNaEmissao.SemLista.Error.Code);
    }

    [Fact]
    public async Task Reconferir_ConfiguracaoMudou_RecusaAntesDaSituacao()
    {
        CenarioDoResultadoDaChamada cenario = new() { Agora = Publicacao.AddDays(1) };
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        PedidoConferido pedido = Pedido(cenario, fase, versao, chamada) with { VersaoConfiguracaoId = Guid.NewGuid() };
        IOrigemDoDocumento origem = Origem(cenario);

        Result<AssinantesDaEmissao> resultado = await origem.ReconferirAsync(pedido, cenario.Agora, CancellationToken.None);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
    }

    [Fact]
    public async Task Reconferir_ResultadoPublicado_RecusaCorrecao()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        PedidoConferido pedido = Pedido(cenario, fase, versao, chamada);
        cenario.PublicarResultado(fase, chamada);

        IOrigemDoDocumento origem = Origem(cenario);
        Result<AssinantesDaEmissao> resultado = await origem.ReconferirAsync(pedido, cenario.Agora, CancellationToken.None);
        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.CorrecaoNaoDisponivel);
    }

    [Fact]
    public async Task ContinuaAtual_DadosInalterados_ContinuaAtual()
    {
        CenarioDaListaDaChamada cenario = new();
        DocumentoDoResultado documento = await cenario.DocumentoAsync();

        bool atual = await cenario.Origem.ContinuaAtualAsync(documento, CancellationToken.None);

        atual.Should().BeTrue();
    }

    [Fact]
    public async Task ContinuaAtual_ResultadoDeUmaPessoaMudou_DeixaDeEstarAtual()
    {
        CenarioDaListaDaChamada cenario = new();
        DocumentoDoResultado documento = await cenario.DocumentoAsync();
        cenario.AlterarResultadoDaAvaliada();

        bool atual = await cenario.Origem.ContinuaAtualAsync(documento, CancellationToken.None);

        atual.Should().BeFalse();
    }

    private static PedidoConferido Pedido(CenarioDoResultadoDaChamada cenario, FaseCronograma fase, VersaoConfiguracao versao,
        ChamadaPublicadaView chamada)
    {
        string item = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single()).Chave;
        return new(cenario.ProcessoId, versao.Id, new(fase.Id, fase.UnidadeResponsavel!.OrigemId),
            OcorrenciaDoItemDoEdital.Criar(cenario.ProcessoId, item, 1), new ChamadaDeOrigem(chamada.ChamadaId), "resumo");
    }

    private static OrigemDaListaDaChamada Origem(CenarioDoResultadoDaChamada cenario)
    {
        LeituraDaListaDaChamada leitura = new(cenario.Localizacao(), cenario.ConferenciaDosImpedimentos(), null!,
            cenario.Vigentes, null!, cenario.Fusos, NullLogger<OrigemDaListaDaChamada>.Instance);
        ConferenciaDosAssinantesDoResultado assinantes = new(new LeituraDosAssinantesDaConfiguracao(null!, null!));
        ConferenciaDaSituacaoDaLista situacao = new(cenario.Vigentes, leitura, assinantes);
        return new OrigemDaListaDaChamada(cenario.Processos, leitura, situacao, cenario.Ciclos, TimeProvider.System);
    }
}

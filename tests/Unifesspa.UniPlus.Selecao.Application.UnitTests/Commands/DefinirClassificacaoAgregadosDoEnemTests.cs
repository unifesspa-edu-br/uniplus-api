namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;
using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DefinirClassificacaoAgregadosDoEnemTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_AgregadoDoCatalogoCitaEdicao_RecusaSemGravar(bool importadaDoEnem)
    {
        ProcessoSeletivo processo = CenarioDaClassificacao.NovoProcessoEnem();
        PrepararProcesso(processo);
        CenarioDaClassificacao cenario = CenarioDaClassificacao.Com(processo).ComRegrasBasicas()
            .ComRegra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), TipoRegra.RegraCalculo);
        ConfigurarAgregadoDoEnem(cenario);

        DefinirClassificacaoCommand comando = importadaDoEnem
            ? CenarioDaClassificacao.ComandoEnemLocal(processo.Id, null, regraCalculo: RegraDeCalculoDaNota.ClassificacaoImportada.Codigo())
            : CenarioDaClassificacao.ComandoDeMediaPonderada(processo.Id);
        Result resultado = await cenario.DefinirAsync(comando);

        resultado.Errors.Should().ContainSingle(e => e.Field == "baseadoEmEnem" && e.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
        await cenario.Fatos.Received(1).ListarAsync(Arg.Any<CancellationToken>());
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportadaDoEnemSemReferencia_RetiraEdicoes()
    {
        ProcessoSeletivo processo = CenarioDaClassificacao.NovoProcessoEnem();
        processo.DefinirClassificacao(ClassificacaoEnemLocal()).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesSemLimites(EdicaoDoEnem.Fato, [OpcaoDoDado.Criar(EdicaoDoEnem.Fato, "2026", "ENEM 2026", 0).Value!]).IsSuccess.Should().BeTrue();
        CenarioDaClassificacao cenario = CenarioDaClassificacao.Com(processo).ComRegrasBasicas()
            .ComRegra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), TipoRegra.RegraCalculo);

        Result resultado = await cenario.DefinirAsync(CenarioDaClassificacao.ComandoEnemLocal(processo.Id, null, regraCalculo: RegraDeCalculoDaNota.ClassificacaoImportada.Codigo()));

        resultado.IsSuccess.Should().BeTrue();
        processo.OpcoesDosDados.Should().NotContain(o => o.DadoCodigo == EdicaoDoEnem.Fato);
        await cenario.Fatos.Received(1).ListarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ClassificacaoEnemLocal_NaoConsultaAgregados()
    {
        ProcessoSeletivo processo = CenarioDaClassificacao.NovoProcessoEnem();
        PrepararProcesso(processo);
        CenarioDaClassificacao cenario = CenarioDaClassificacao.Com(processo).ComRegrasBasicas().ComResolucaoDosPesos();

        Result resultado = await cenario.DefinirAsync(CenarioDaClassificacao.ComandoEnemLocal(processo.Id, CenarioDaClassificacao.ResolucaoDePesos));

        resultado.IsSuccess.Should().BeTrue();
        processo.OpcoesDosDados.Should().Contain(o => o.DadoCodigo == EdicaoDoEnem.Fato);
        await cenario.Fatos.DidNotReceive().ListarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RegraNaoResolvida_NaoConsultaAgregados()
    {
        ProcessoSeletivo processo = CenarioDaClassificacao.NovoProcessoEnem();
        CenarioDaClassificacao cenario = CenarioDaClassificacao.Com(processo).SemNenhumaRegraNoCatalogo();

        Result resultado = await cenario.DefinirAsync(CenarioDaClassificacao.ComandoDeMediaPonderada(processo.Id));

        resultado.IsFailure.Should().BeTrue();
        await cenario.Fatos.DidNotReceive().ListarAsync(Arg.Any<CancellationToken>());
    }

    private static void ConfigurarAgregadoDoEnem(CenarioDaClassificacao cenario)
    {
        cenario.Fatos.ListarAsync(Arg.Any<CancellationToken>()).Returns([CatalogoDoConjuntoBasico.Fatos[0] with
        {
            Codigo = "AGREGADO_ENEM", Binding = VinculoDeFato.De(MecanismoDoVinculo.ResumoDeGrupo, EdicaoDoEnem.Fato),
        }]);
    }

    private static void PrepararProcesso(ProcessoSeletivo processo)
    {
        processo.DefinirClassificacao(ClassificacaoEnemLocal()).IsSuccess.Should().BeTrue();
        processo.DefinirOpcoesSemLimites(EdicaoDoEnem.Fato, [OpcaoDoDado.Criar(EdicaoDoEnem.Fato, "2026", "ENEM 2026", 0).Value!]).IsSuccess.Should().BeTrue();
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, "AGREGADO_ENEM", Operador.Igual, JsonSerializer.SerializeToElement("2026")).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, "SIM", [condicao]).Value!;
        processo.DefinirRegrasDerivacao([ConfiguracaoDerivacaoFato.Criar("RESULTADO", [regra]).Value!]).IsSuccess.Should().BeTrue();
    }

    private static ConfiguracaoClassificacao ClassificacaoEnemLocal() => ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ReferenciaRegra.De(RegraDeCalculoDaNota.MediaPonderada.Codigo(), "v1", new string('a', 64)),
            RegraArredondamento = ReferenciaRegra.De(RegraDeArredondamentoDaNota.Truncar.Codigo(), "v1", new string('b', 64)),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = ReferenciaRegra.De(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "v1", new string('b', 64)),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
            EscalaNotaFinal = 100m,
        }).Value!;
}

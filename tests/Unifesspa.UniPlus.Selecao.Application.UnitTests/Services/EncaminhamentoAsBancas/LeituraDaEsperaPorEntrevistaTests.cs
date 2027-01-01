namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LeituraDaEsperaPorEntrevistaTests
{
    private static readonly DateTimeOffset Instante = DateTimeOffset.UnixEpoch;

    [Fact]
    public async Task Ordenar_PrimeirosEnvios_DevolveMaiorDeCadaPessoaEmOrdem()
    {
        (AnaliseNoLugar analise, ConvocacaoView primeira, ConvocacaoView segunda) = await PrepararAsync();
        PrimeiroEnvioDaConvocacao[] envios = [new(primeira.Id, "UM", Instante), new(primeira.Id, "DOIS", Instante.AddMinutes(3)),
            new(segunda.Id, "UM", Instante.AddMinutes(1)), new(segunda.Id, "DOIS", Instante.AddMinutes(2))];
        IReadOnlyList<ConvocacaoEmEspera> resultado = LeituraDaEsperaPorEntrevista.Ordenar([primeira, segunda], analise, envios);
        resultado.Select(static e => (e.Convocacao.Id, e.Conclusao)).Should().Equal(
            (segunda.Id, Instante.AddMinutes(2)), (primeira.Id, Instante.AddMinutes(3)));
    }

    [Fact]
    public async Task Ordenar_FaltaComprovanteObrigatorio_NaoIncluiConvocacao()
    {
        (AnaliseNoLugar analise, ConvocacaoView primeira, _) = await PrepararAsync();
        LeituraDaEsperaPorEntrevista.Ordenar([primeira], analise, [new(primeira.Id, "UM", Instante)]).Should().BeEmpty();
    }

    [Fact]
    public async Task Ordenar_MesmoInstante_DesempataPelaConvocacao()
    {
        (AnaliseNoLugar analise, ConvocacaoView primeira, ConvocacaoView segunda) = await PrepararAsync();
        PrimeiroEnvioDaConvocacao[] envios = [new(primeira.Id, "UM", Instante), new(primeira.Id, "DOIS", Instante),
            new(segunda.Id, "UM", Instante), new(segunda.Id, "DOIS", Instante)];
        LeituraDaEsperaPorEntrevista.Ordenar([segunda, primeira], analise, envios).Select(static e => e.Convocacao.Id)
            .Should().Equal(new[] { primeira.Id, segunda.Id }.Order());
    }

    [Fact]
    public async Task ListarEspera_ConvocacaoJaEncaminhada_NaoInclui()
    {
        CenarioDaIndicacao cenario = new();
        BancaDaEtapa banca = cenario.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        ConvocacaoView pessoa = cenario.QueEnviou("LB_PPI");
        (await cenario.IndicarAsync(banca.Id, banca.Id, pessoa.Id)).IsSuccess.Should().BeTrue();
        LeituraDosConvocadosNaIndicacao leitura = new(cenario.Convocacoes, cenario.Preenchimentos, cenario.Encaminhamentos,
            new(cenario.Dados.Inscricoes, cenario.Dados.Resolucao()));
        LeituraDaEsperaPorEntrevista espera = new(cenario.Convocacoes, cenario.Dados.Configuracoes, leitura, cenario.Encaminhamentos);
        (await espera.ListarEsperaAsync(pessoa.ChamadaId, banca.Id, CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarEspera_FormularioNaoEnviado_NaoInclui()
    {
        CenarioDaIndicacao cenario = new();
        BancaDaEtapa banca = cenario.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        ConvocacaoView pessoa = cenario.Convocada("LB_PPI");
        LeituraDosConvocadosNaIndicacao leitura = new(cenario.Convocacoes, cenario.Preenchimentos, cenario.Encaminhamentos,
            new(cenario.Dados.Inscricoes, cenario.Dados.Resolucao()));
        LeituraDaEsperaPorEntrevista espera = new(cenario.Convocacoes, cenario.Dados.Configuracoes, leitura, cenario.Encaminhamentos);
        (await espera.ListarEsperaAsync(pessoa.ChamadaId, banca.Id, CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task ListarEspera_ReenvioNaoMudaOrdem_UsaPrimeiroComprovante()
    {
        CenarioDaIndicacao cenario = new();
        BancaDaEtapa banca = cenario.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, banca));
        ConvocacaoView primeira = cenario.QueEnviou("LB_PPI");
        ConvocacaoView segunda = cenario.QueEnviou("LB_PPI");
        cenario.Encaminhamentos.PrimeirosEnvios.AddRange([new(primeira.Id, "HABILITACAO", Instante),
            new(segunda.Id, "HABILITACAO", Instante.AddMinutes(1)), new(primeira.Id, "HABILITACAO", Instante.AddMinutes(2))]);
        LeituraDosConvocadosNaIndicacao leitura = new(cenario.Convocacoes, cenario.Preenchimentos, cenario.Encaminhamentos,
            new(cenario.Dados.Inscricoes, cenario.Dados.Resolucao()));
        LeituraDaEsperaPorEntrevista espera = new(cenario.Convocacoes, cenario.Dados.Configuracoes, leitura, cenario.Encaminhamentos);
        (await espera.ListarEsperaAsync(primeira.ChamadaId, banca.Id, CancellationToken.None))
            .Select(static e => e.Convocacao.Id).Should().Equal(primeira.Id, segunda.Id);
    }

    private static async Task<(AnaliseNoLugar, ConvocacaoView, ConvocacaoView)> PrepararAsync()
    {
        CenarioDoEncaminhamento cenario = new();
        BancaDaEtapa banca = cenario.Banca("entrevista", TipoDeBanca.Entrevista, "LB_PPI");
        cenario.ComEtapas(CenarioDoEncaminhamento.Etapa(1, banca));
        LugarQueRecebeConvocados lugar = (await cenario.LugaresAsync()).Single();
        lugar = lugar with { FormulariosObrigatorios = [CodigoDoFormulario.Criar("UM").Value!, CodigoDoFormulario.Criar("DOIS").Value!] };
        return (new(lugar, lugar.Analises.Single()), cenario.Convocada("LB_PPI"), cenario.Convocada("LB_PPI"));
    }
}

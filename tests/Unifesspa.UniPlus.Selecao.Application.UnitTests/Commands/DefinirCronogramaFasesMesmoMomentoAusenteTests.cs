namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

/// <summary>
/// A marca "no mesmo momento da anterior" ausente ou nula é recusada como campo obrigatório, no campo da fase, junto das
/// demais recusas do pedido; falso informado é uma escolha, e a fase é gravada com ele.
/// </summary>
public sealed class DefinirCronogramaFasesMesmoMomentoAusenteTests
{
    private static (CenarioDoCronogramaDeFases Cenario, FaseCronogramaInput Fase) CenarioComUmaFase()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        FaseCronogramaInput fase = cenario.CadastrarFase(FaseCanonicaDoResultadoFinal()) with { Ordem = 1 };
        return (cenario, fase);
    }

    private static FaseCronogramaInput ComMarcasEProdutoRecusados(FaseCronogramaInput fase) =>
        fase with
        {
            NoMesmoMomentoDaAnterior = null,
            Inicio = new DateTimeOffset(2026, 2, 10, 0, 0, 0, TimeSpan.Zero),
            Fim = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
            Produtos = [new ProdutoDaFaseInput(AtoDaClassificacao, "PAPEL_QUE_NAO_EXISTE")],
        };

    [Fact(DisplayName = "A marca ausente é recusada no campo da fase e nada é gravado")]
    public async Task Handle_MarcaAusente_RecusaComoObrigatorio()
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = CenarioComUmaFase();

        Result resultado = await cenario.DefinirFasesAsync(fase with { NoMesmoMomentoDaAnterior = null });

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("fases[0].noMesmoMomentoDaAnterior", CodigosDeValidacao.Obrigatorio));
        cenario.Processo.CronogramaFases.Should().BeEmpty();
    }

    [Fact(DisplayName = "A marca declarada falsa é uma escolha e a fase é gravada sem ela")]
    public async Task Handle_MarcaFalsa_Grava()
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = CenarioComUmaFase();

        Result resultado = await cenario.DefinirFasesAsync(fase with { NoMesmoMomentoDaAnterior = false });

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        cenario.Processo.CronogramaFases.Single().NoMesmoMomentoDaAnterior.Should().BeFalse();
    }

    [Fact(DisplayName = "A marca ausente sai junto do produto recusado, na ordem dos campos; o período invertido não entra porque a fase com produto recusado não é criada")]
    public async Task Handle_VariasRecusasNaMesmaFase_AcumulaAsDuasNaOrdem()
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = CenarioComUmaFase();
        FaseCronogramaInput recusada = ComMarcasEProdutoRecusados(fase);

        Result resultado = await cenario.DefinirFasesAsync(recusada);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code, e.Error.Message)).Should().Equal(
            ("fases[0].noMesmoMomentoDaAnterior", CodigosDeValidacao.Obrigatorio, "Informe se a fase acontece no mesmo momento da fase anterior."),
            ("fases[0].produtos[0].papel", "ProdutoDaFase.PapelDesconhecido", "O papel declarado não é um dos aceitos — use 'PRELIMINAR', 'DEFINITIVO' ou nenhum."));
        cenario.Processo.CronogramaFases.Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase canônica inexistente da primeira fase não oculta a marca ausente da fase seguinte")]
    public async Task Handle_FaseCanonicaInexistenteEMarcaAusenteNaSeguinte_AcumulaAsDuas()
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = CenarioComUmaFase();
        FaseCronogramaInput inexistente = EntradaDaFase(Guid.CreateVersion7()) with { Ordem = 1 };

        Result resultado = await cenario.DefinirFasesAsync(inexistente, fase with { Ordem = 2, NoMesmoMomentoDaAnterior = null });

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("fases[0].faseCanonicaId", "FaseCronograma.FaseCanonicaNaoEncontrada"), ("fases[1].noMesmoMomentoDaAnterior", CodigosDeValidacao.Obrigatorio));
    }
}

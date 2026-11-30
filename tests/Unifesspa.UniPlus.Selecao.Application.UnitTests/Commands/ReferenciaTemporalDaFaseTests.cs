namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.FasesDoCronogramaDeTeste;

public sealed class ReferenciaTemporalDaFaseTests
{
    private static (CenarioDoCronogramaDeFases Cenario, FaseCronogramaInput Fase) Cenario()
    {
        CenarioDoCronogramaDeFases cenario = CenarioDoCronogramaDeFases.EmRascunho().ComTipoDeAto(TipoAtoDaClassificacao());
        return (cenario, cenario.CadastrarFase(FaseCanonicaDoResultadoFinal()) with { Ordem = 1 });
    }

    [Theory]
    [InlineData("FIM_INSCRICAO", ReferenciaTipo.FimInscricao)]
    [InlineData("INICIO_FASE", ReferenciaTipo.InicioFase)]
    [InlineData("FIM_FASE", ReferenciaTipo.FimFase)]
    [InlineData("DATA_ESPECIFICA", ReferenciaTipo.DataEspecifica)]
    public async Task Handle_ReferenciaValida_GravaEConservaId(string codigo, ReferenciaTipo tipo)
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = Cenario();
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        Guid id = cenario.Processo.CronogramaFases.Single().Id;
        DateOnly? data = tipo == ReferenciaTipo.DataEspecifica ? new DateOnly(2027, 3, 1) : null;
        Guid? citada = tipo is ReferenciaTipo.InicioFase or ReferenciaTipo.FimFase ? fase.FaseCanonicaId : null;
        Result resultado = await cenario.DefinirFasesAsync(fase with { ReferenciaTemporalDosDados = new(codigo, data, citada) });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FaseCronograma gravada = cenario.Processo.CronogramaFases.Single();
        gravada.Id.Should().Be(id);
        gravada.ReferenciaTemporalDosDados!.Tipo.Should().Be(tipo);
        gravada.ReferenciaTemporalDosDados.Data.Should().Be(data);
        gravada.ReferenciaTemporalDosDados.FaseId.Should().Be(citada is null ? null : id);
        (await cenario.DefinirFasesAsync(fase)).IsSuccess.Should().BeTrue();
        gravada.ReferenciaTemporalDosDados.Should().BeNull();
    }

    [Fact]
    public async Task Handle_FaseForaEDataIncoerente_AcumulaRecusas()
    {
        (CenarioDoCronogramaDeFases cenario, FaseCronogramaInput fase) = Cenario();
        Result resultado = await cenario.DefinirFasesAsync(fase with
        {
            ReferenciaTemporalDosDados = new("FIM_FASE", new DateOnly(2027, 3, 1), Guid.NewGuid()),
            NoMesmoMomentoDaAnterior = null,
        });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Contain(
        [
            ("fases[0].noMesmoMomentoDaAnterior", CodigosDeValidacao.Obrigatorio),
            ("fases[0].referenciaTemporalDosDados.data", "ReferenciaTemporalFatos.DataIncoerenteComTipo"),
            ("fases[0].referenciaTemporalDosDados.faseCanonicaId", "ReferenciaTemporalFatos.FaseNaoPertenceAoProcesso"),
        ]);
    }
}

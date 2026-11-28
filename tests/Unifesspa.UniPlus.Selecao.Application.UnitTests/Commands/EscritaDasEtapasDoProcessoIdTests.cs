namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

/// <summary>O pedido de definir etapas: a etapa nova (sem id ou com o identificador vazio) não é recusada como id repetido.</summary>
public sealed class EscritaDasEtapasDoProcessoIdTests
{
    private static EtapaProcessoInput Etapa(string nome, int ordem, Guid? id) =>
        EtapaInput(nome, CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 2m, null, ordem, id);

    [Fact(DisplayName = "Duas etapas novas com o identificador vazio não recebem a recusa de id repetido")]
    public void DuasEtapasNovasComIdentificadorVazio_SemRecusa() =>
        EscritaDasEtapasDoProcesso.Conferir([Etapa("Objetiva", 1, Guid.Empty), Etapa("Redação", 2, Guid.Empty)]).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Duas etapas novas sem identificador não recebem a recusa de id repetido")]
    public void DuasEtapasNovasSemIdentificador_SemRecusa() =>
        EscritaDasEtapasDoProcesso.Conferir([Etapa("Objetiva", 1, null), Etapa("Redação", 2, null)]).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Uma etapa existente e uma etapa nova com o identificador vazio não recebem a recusa de id repetido")]
    public void EtapaExistenteEEtapaNovaVazia_SemRecusa() =>
        EscritaDasEtapasDoProcesso.Conferir([Etapa("Objetiva", 1, Guid.CreateVersion7()), Etapa("Redação", 2, Guid.Empty)]).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "O mesmo identificador informado em duas etapas continua recusado a partir da segunda ocorrência")]
    public void MesmoIdentificadorInformado_RecusaDaSegundaEmDiante()
    {
        Guid id = Guid.CreateVersion7();

        Result resultado = EscritaDasEtapasDoProcesso.Conferir([Etapa("Objetiva", 1, id), Etapa("Redação", 2, id)]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(("etapas[1].id", "ProcessoSeletivo.IdEtapaDuplicado"));
    }
}

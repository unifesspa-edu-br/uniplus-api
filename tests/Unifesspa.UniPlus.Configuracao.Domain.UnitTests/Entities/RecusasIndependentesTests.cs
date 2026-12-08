namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class RecusasIndependentesTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Oferta_TurnoInvalidoERepetido_ReuneRecusas(bool atualizar)
    {
        var declaracao = new DeclaracaoDaOfertaDeCurso(
            "OFERTA_VALIDA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO", "MATUTINO", "INEXISTENTE"]);
        IReadOnlyList<FieldError> erros = atualizar
            ? MontagemDaOfertaDeCurso.Criar().Value!.Atualizar(declaracao).Errors
            : OfertaCurso.Criar(MontagemDaOfertaDeCurso.CursoId, MontagemDaOfertaDeCurso.LocalOfertaId, MontagemDaOfertaDeCurso.Unidade(), declaracao).Errors;
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("turnos", OfertaCursoErrorCodes.TurnoInvalido), ("turnos", OfertaCursoErrorCodes.TurnoRepetido));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Peso_CorteInvalidoEPesosZerados_ReuneRecusas(bool atualizar)
    {
        AreaInformada[] areas = [.. PesoAreaEnem.Areas.Select((a, i) => new AreaInformada(a.Codigo, 0m, i == 0 ? -1m : null))];
        IReadOnlyList<FieldError> erros = atualizar
            ? PesoAreaEnemDeTeste.Criar().Value!.Atualizar(areas, PesoAreaEnemDeTeste.BaseLegal).Errors
            : PesoAreaEnemDeTeste.Criar(areas).Errors;
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("areas[0].corte", PesoAreaEnemErrorCodes.CorteNegativo), ("areas", PesoAreaEnemErrorCodes.PesosSomamZero));
    }
}

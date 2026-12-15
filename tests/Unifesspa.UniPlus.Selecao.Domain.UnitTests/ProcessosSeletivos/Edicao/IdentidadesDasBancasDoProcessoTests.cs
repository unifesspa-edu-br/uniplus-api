namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentidadesDasBancasDoProcessoTests
{
    [Fact]
    public void DefinirCronogramaFases_ComBancas_MantemUniaoDasIdentidades()
    {
        ProcessoSeletivo processo = ProcessoComFaseEEtapa();
        FaseCronograma nova = Fase("OUTRA", 2);
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, nova], [], new([])).IsSuccess.Should().BeTrue();
        ConferirIdentidades(processo);
        processo.IdentidadesDasBancas.Should().Contain(banca => banca.Id == nova.BancasRequeridas.Single().Id);
    }

    [Fact]
    public void DefinirEtapas_ComBancas_MantemUniaoDasIdentidades()
    {
        ProcessoSeletivo processo = ProcessoComFaseEEtapa();
        EtapaProcesso nova = Etapa("AVALIACAO");
        processo.DefinirEtapas([nova], new([])).IsSuccess.Should().BeTrue();
        ConferirIdentidades(processo);
        processo.IdentidadesDasBancas.Should().Contain(banca => banca.Id == nova.Bancas.Single().Id);
    }

    [Fact]
    public void NascerDoDocumentoDoRascunho_ComBancas_AdotaIdentidadesVinculadas()
    {
        ProcessoSeletivo original = ProcessoComFaseEEtapa();
        Guid id = Guid.CreateVersion7();
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(id, original.UnidadeAdministradoraOrigemId, original.Declaracao());
        ConferirIdentidades(processo);
        processo.IdentidadesDasBancas.Should().HaveCount(2);
    }

    [Fact]
    public void DefinirEtapas_FaseInexistente_PreservaIdentidades()
    {
        ProcessoSeletivo processo = ProcessoComFaseEEtapa();
        IdentidadeDaBanca[] anteriores = [.. processo.IdentidadesDasBancas];
        processo.DefinirEtapas([Etapa("INEXISTENTE")], new([])).IsFailure.Should().BeTrue();
        processo.IdentidadesDasBancas.Should().Equal(anteriores);
        ConferirIdentidades(processo);
    }

    [Fact]
    public void DefinirCronogramaFases_FaseRemovida_RetiraIdentidadesDaFaseEDaEtapa()
    {
        ProcessoSeletivo processo = ProcessoComFaseEEtapa();
        Guid[] removidas = [.. processo.IdentidadesDasBancas.Select(static banca => banca.Id)];
        FaseCronograma mantida = Fase("OUTRA", 2);
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, mantida], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirCronogramaFases([mantida], [], new([])).IsSuccess.Should().BeTrue();
        processo.IdentidadesDasBancas.Should().NotContain(banca => removidas.Contains(banca.Id));
        processo.Etapas.Should().BeEmpty();
        ConferirIdentidades(processo);
    }

    private static ProcessoSeletivo ProcessoComFaseEEtapa()
    {
        ProcessoSeletivo processo = ConfiguracaoDeclaradaDeTeste.NovoProcesso();
        processo.DefinirCronogramaFases([Fase("AVALIACAO", 1)], [], new([])).IsSuccess.Should().BeTrue();
        processo.DefinirEtapas([Etapa("AVALIACAO")], new([])).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static FaseCronograma Fase(string codigo, int ordem) =>
        new ModeloDeFase(codigo, ordem) { Bancas = [BancasDeTeste.DaHomologacaoDasInscricoesDaFase()] }.Criar();

    private static EtapaProcesso Etapa(string fase) =>
        new ModeloDeEtapa("Prova") { FaseCodigo = fase, Bancas = [BancasDeTeste.DeRecursosDaEtapa()] }.Criar();

    private static void ConferirIdentidades(ProcessoSeletivo processo)
    {
        IEnumerable<(Guid Id, ChaveLocal Chave, LugarDaBanca Lugar)> esperadas = processo.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas)
            .Select(static banca => (banca.Id, banca.Chave, LugarDaBanca.Fase))
            .Concat(processo.Etapas.SelectMany(static etapa => etapa.Bancas)
                .Select(static banca => (banca.Id, banca.Chave, LugarDaBanca.Etapa)));
        processo.IdentidadesDasBancas.Select(static banca => (banca.Id, banca.Chave, banca.Lugar)).Should().BeEquivalentTo(esperadas);
        processo.IdentidadesDasBancas.Should().OnlyContain(banca => banca.ProcessoSeletivoId == processo.Id);
    }
}

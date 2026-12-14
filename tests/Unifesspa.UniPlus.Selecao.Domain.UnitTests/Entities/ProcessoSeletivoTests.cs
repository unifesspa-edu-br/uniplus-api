namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoProcessoSeletivoEmRascunho;

/// <summary>
/// Cobertura das invariantes do agregado-raiz <see cref="ProcessoSeletivo"/> na fundação:
/// criação em rascunho, etapas pontuadas e divisor da média.
/// </summary>
public sealed class ProcessoSeletivoTests
{
    [Fact(DisplayName = "Criar inicia o processo em rascunho (CA-01)")]
    public void CriarProcesso_IniciaEmRascunho()
    {
        ProcessoSeletivo processo = NovoProcesso();

        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
        processo.Identidade.Nome.Should().Be("PS 2026 — SiSU");
        processo.Identidade.TipoProcesso.Should().Be(TiposDeProcessoDeTeste.Sisu);
        processo.Etapas.Should().BeEmpty();
        processo.AtendimentoEspecializado.Should().BeNull();
    }

    [Fact(DisplayName = "Criar sem tipo lanca ArgumentException")]
    public void Criar_SemTipo_Lanca()
    {
        Action act = () => NovoProcesso("PS 2026", TiposDeProcessoDeTeste.Nenhum);

        act.Should().Throw<ArgumentException>().WithParameterName("tipoProcesso");
    }

    [Fact(DisplayName = "Criar sem origem dos candidatos lanca ArgumentException (§3.4)")]
    public void Criar_SemOrigemCandidatos_Lanca()
    {
        Action act = () => NovoProcesso("PS 2026", TiposDeProcessoDeTeste.Sisu, (OrigemCandidatos)99);

        act.Should().Throw<ArgumentException>().WithParameterName("origemCandidatos");
    }

    [Fact(DisplayName = "Criar sem unidade administradora (Guid.Empty) lanca ArgumentException (CA-04)")]
    public void Criar_SemUnidadeAdministradoraOrigemId_Lanca()
    {
        Action act = () => NovoProcesso("PS 2026", TiposDeProcessoDeTeste.Sisu, unidadeAdministradoraOrigemId: Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("unidadeAdministradoraOrigemId");
    }

    [Fact(DisplayName = "Criar congela a identidade da unidade administradora (CA-03)")]
    public void CriarProcesso_CongelaUnidadeAdministradora()
    {
        Guid unidadeId = Guid.NewGuid();
        UnidadeAdministradoraSnapshot snapshot = UnidadeAdministradoraCeps();

        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "PS 2026", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, unidadeId, snapshot, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadoresDeTeste.Novo());

        processo.UnidadeAdministradoraOrigemId.Should().Be(unidadeId);
        processo.Identidade.UnidadeAdministradora.Should().BeSameAs(snapshot);
    }

    [Fact(DisplayName = "Criar guarda a identidade completa, com o nome sem espaços nas pontas, e a unidade dona fora dela")]
    public void CriarProcesso_GuardaAIdentidadeCompleta()
    {
        Guid unidadeId = Guid.NewGuid();
        UnidadeAdministradoraSnapshot unidade = UnidadeAdministradoraCeps();
        IdentificadorLegivel identificador = IdentificadoresDeTeste.Novo();

        ProcessoSeletivo processo = ProcessoSeletivo.Criar(
            "  PS 2026  ", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, unidadeId, unidade, LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificador);

        IdentidadeDoProcessoConferida identidade = processo.Identidade.Conferida();
        identidade.Nome.Should().Be("PS 2026");
        identidade.TipoProcesso.Should().Be(TiposDeProcessoDeTeste.Sisu);
        identidade.OrigemCandidatos.Should().Be(OrigemCandidatos.ImportacaoExterna);
        identidade.IdentificadorLegivel.Should().Be(identificador);
        identidade.UnidadeAdministradora.Should().BeSameAs(unidade);
        processo.UnidadeAdministradoraOrigemId.Should().Be(unidadeId);
    }

    [Fact(DisplayName = "Etapa classificatoria ou ambas com peso compõe o divisor da media (CA-02)")]
    public void Etapa_ComponeDivisorDaMedia()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result result = processo.DefinirEtapas(
        [
            EtapaDeProva("Prova Objetiva", CaraterEtapa.Classificatoria, 1, 3m, null),
            EtapaDeProva("Redação", CaraterEtapa.Ambas, 2, 2m, 5m),
            EtapaDeProva("Banca de heteroidentificação", CaraterEtapa.Eliminatoria, 3, null, null),
        ], new([]));

        // Só as etapas que pontuam (classificatória/ambas, com peso) entram no divisor: 3 + 2 = 5.
        result.IsSuccess.Should().BeTrue();
        processo.Declaracao().Avaliacao.CalcularDivisorMedia().Should().Be(5m);
    }

    [Fact(DisplayName = "DefinirEtapas com ordem duplicada é recusado")]
    public void DefinirEtapas_OrdemDuplicada_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result result = processo.DefinirEtapas(
        [
            EtapaDeProva("Prova Objetiva", CaraterEtapa.Classificatoria, 1, 3m, null),
            EtapaDeProva("Redação", CaraterEtapa.Classificatoria, 1, 2m, null),
        ], new([]));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("ProcessoSeletivo.OrdemEtapaDuplicada");
    }

    [Fact(DisplayName = "DefinirEtapas só com etapa eliminatoria (nenhuma compõe nota) é recusado")]
    public void DefinirEtapas_NenhumaComponeNota_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result result = processo.DefinirEtapas(
        [
            EtapaDeProva("Banca de heteroidentificação", CaraterEtapa.Eliminatoria, 1, null, null),
        ], new([]));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("ProcessoSeletivo.NenhumaEtapaComponeNota");
    }

    [Fact(DisplayName = "DefinirEtapas com classificatoria sem peso (nenhuma compõe nota) é recusado")]
    public void DefinirEtapas_ClassificatoriaSemPeso_Recusa()
    {
        ProcessoSeletivo processo = NovoProcesso();

        Result result = processo.DefinirEtapas(
        [
            EtapaDeProva("Análise de histórico", CaraterEtapa.Classificatoria, 1, null, null),
        ], new([]));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("ProcessoSeletivo.NenhumaEtapaComponeNota");
    }

    [Fact(DisplayName = "DefinirEtapas substitui a colecao anterior por inteiro")]
    public void DefinirEtapas_Substitui()
    {
        ProcessoSeletivo processo = NovoProcesso();
        processo.DefinirEtapas([EtapaDeProva("Prova Objetiva", CaraterEtapa.Classificatoria, 1, 3m, null)], new([]));

        processo.DefinirEtapas([EtapaDeProva("Entrevista", CaraterEtapa.Ambas, 1, 1m, null)], new([]));

        processo.Etapas.Should().HaveCount(1);
        processo.Etapas.Single().Nome.Should().Be("Entrevista");
    }
}

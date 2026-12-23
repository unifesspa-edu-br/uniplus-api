namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDosVinculosDePreAnalise;

public sealed class VinculosDaPreAnaliseNaEtapaTests
{
    private static readonly DeclaracaoDaAvaliacaoDaEtapa SemNota = new(null, null, null, null, null, null, null);

    [Theory]
    [InlineData("fase", "etapa", true)]
    [InlineData("fase", null, false)]
    [InlineData(null, "etapa", false)]
    [InlineData(null, null, false)]
    public void Recusas_ProdutorasSimultaneas_SoRecusaAsDuas(string? fase, string? etapa, bool recusada)
    {
        IReadOnlyList<FieldError> recusas = new VinculosDaPreAnalise(fase, etapa, null).Recusas();

        recusas.Select(static r => r.Error.Code).Should().Equal(recusada ? [EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas] : []);
    }

    [Fact]
    public void Recusas_ProdutorasSimultaneas_UsaOTextoEOCampoDaEtapaProdutora()
    {
        FieldError recusa = new VinculosDaPreAnalise("fase", "etapa", null).Recusas().Should().ContainSingle().Which;

        recusa.Field.Should().Be("etapaProdutoraChave");
        recusa.Error.Message.Should().Be("Indique a fase produtora ou a etapa produtora.");
    }

    [Fact]
    public void Recusas_ChavesForaDoFormatoDeChaveLocal_RecusaCadaUmaNoSeuCampo()
    {
        IReadOnlyList<FieldError> recusas = new VinculosDaPreAnalise("Fase Errada", null, "outra errada").Recusas();

        recusas.Select(static r => r.Field).Should().Equal("faseProdutoraChave", "etapaDePreAnaliseChave");
        recusas.Select(static r => r.Error.Code).Should().OnlyContain(codigo => codigo == ChaveLocal.CodigoDeErro);
    }

    [Theory]
    [InlineData("fase", null, "fase", null, true)]
    [InlineData("fase", null, "fase", "etapa", true)]
    [InlineData("fase", null, "outra_fase", null, false)]
    [InlineData(null, "etapa", "fase", "etapa", true)]
    [InlineData(null, "etapa", "fase", "outra_etapa", false)]
    [InlineData(null, "etapa", "fase", null, false)]
    [InlineData(null, null, "fase", null, false)]
    public void LigamAoFormulario_FaseOuEtapaProdutora_SoOFormularioDaProdutoraDeclarada(
        string? faseProdutora, string? etapaProdutora, string faseDoFormulario, string? produtoraDoFormulario, bool esperado) =>
        new VinculosDaPreAnalise(faseProdutora, etapaProdutora, null).LigamAoFormulario(faseDoFormulario, produtoraDoFormulario).Should().Be(esperado);

    [Fact]
    public void Criar_ProdutorasSimultaneasENomeVazio_AcumulaAsRecusasDaDeclaracao()
    {
        Result<EtapaProcesso> criada = EtapaProcesso.Criar(
            ChaveLocal.Criar("conferir").Value, IdentificacaoDaConferencia(nome: " ", new("fase", "etapa", null)), SemNota);

        criada.Errors.Select(static e => e.Field).Should().Equal("nome", "etapaProdutoraChave");
    }

    [Fact]
    public void DeclararEtapa_ProdutorasSimultaneas_RecusaNaDeclaracaoDaEtapa()
    {
        EtapaDeclarada declarada = EtapaDeclarada.Declarar(
            Guid.CreateVersion7(), IdentificacaoDaConferencia("Conferência", new("fase", "etapa", null)),
            new(SemNota, [], null), new(null, null), new([], [], []), []);

        declarada.Recusas.Select(static e => e.Error.Code).Should().Equal(EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas);
    }

    [Fact]
    public void Criar_ComVinculos_GuardaAsTresChaves()
    {
        EtapaProcesso etapa = Conferencia("conferir", 1, new("fase", null, "outra"));

        etapa.FaseProdutoraChave.Should().Be("fase");
        etapa.EtapaProdutoraChave.Should().BeNull();
        etapa.EtapaDePreAnaliseChave.Should().Be("outra");
        etapa.Vinculos.Should().Be(new VinculosDaPreAnalise("fase", null, "outra"));
    }

    [Fact]
    public void Criar_SemVinculos_NaoDeclaraNenhumaChave()
    {
        EtapaProcesso etapa = Conferencia("conferir", 1);

        etapa.Vinculos.Should().Be(VinculosDaPreAnalise.Nenhum);
        etapa.Vinculos.Declara.Should().BeFalse();
    }

    [Fact]
    public void AtualizarDados_SemVinculos_RetiraAsChavesDeclaradas()
    {
        EtapaProcesso etapa = Conferencia("conferir", 1, new(null, "producao", null));
        IdentificacaoDaEtapa semVinculos = IdentificacaoDaConferencia("Conferir", null);

        etapa.AtualizarDados(semVinculos, SemNota).IsSuccess.Should().BeTrue();

        etapa.Vinculos.Should().Be(VinculosDaPreAnalise.Nenhum);
    }

    [Fact]
    public void AtualizarDados_ProdutorasSimultaneas_RecusaSemAlterarAsChaves()
    {
        EtapaProcesso etapa = Conferencia("conferir", 1, new("fase", null, null));

        Result resultado = etapa.AtualizarDados(IdentificacaoDaConferencia("Conferir", new("fase", "etapa", null)), SemNota);

        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas);
        etapa.Vinculos.Should().Be(new VinculosDaPreAnalise("fase", null, null));
    }

    [Fact]
    public void Declaracao_EtapaReidratadaComAsDuasProdutoras_LeComoDeclaradaERecusa()
    {
        EtapaProcesso etapa = EtapaProcesso.Reidratar(
            ChaveLocal.Criar("conferir").Value, Guid.CreateVersion7(), IdentificacaoDaConferencia("Conferir", new("fase", "etapa", null)), SemNota, null);

        etapa.Declaracao().Recusas.Select(static e => e.Error.Code).Should().Contain(EtapaProcessoErrorCodes.ProdutorasDeDadosSimultaneas);
    }

    private static IdentificacaoDaEtapa IdentificacaoDaConferencia(string nome, VinculosDaPreAnalise? vinculos) => new(
        nome, CaraterEtapa.Conferencia,
        TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "TIPO", "Tipo", new(false, false, false, false, true)).Value!,
        1, "RESULTADO_FINAL", vinculos);
}

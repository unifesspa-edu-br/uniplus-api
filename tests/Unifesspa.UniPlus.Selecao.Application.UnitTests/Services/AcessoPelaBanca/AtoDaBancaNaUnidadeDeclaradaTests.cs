namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>O ato da banca se decide na unidade que cuida dela: a que a etapa declara e, sem ela, a da fase.</summary>
public sealed class AtoDaBancaNaUnidadeDeclaradaTests
{
    private const string Fase = "HOMOLOGACAO";

    [Fact(DisplayName = "O ato da banca da etapa se decide na unidade que a etapa declara")]
    public void BancaDaEtapa_ComDeclaracao_DecideNaDeclarada()
    {
        EtapaProcesso etapa = EtapaDaNota(Fase, BancaDeImportacaoNaEtapa("importacao_da_etapa"));
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, []);

        AtoAutorizadoDaBanca ato = Ato(fase, etapa)!;

        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Cga.OrigemId));
        ato.Recurso(Guid.CreateVersion7(), ClassificacaoDeProtecao.Interno).Value!.UnidadeProprietariaId.Should().Be(UnidadesDeTeste.Cga.OrigemId);
    }

    [Fact(DisplayName = "Sem declaração, o ato da banca da etapa se decide na unidade da fase")]
    public void BancaDaEtapa_SemDeclaracao_DecideNaDaFase()
    {
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, []);

        Ato(fase, EtapaDaNota(Fase, BancaDeImportacaoNaEtapa("importacao_da_etapa")))!.Fase
            .Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
    }

    [Fact(DisplayName = "A banca da própria fase segue a unidade da fase, mesmo com declaração na etapa")]
    public void BancaDaFase_ComDeclaracaoNaEtapa_DecideNaDaFase()
    {
        EtapaProcesso etapa = EtapaDaNota(Fase);
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);
        FaseCronograma fase = FaseQueConfirmaOInep(Fase, 1, 2026, [BancaDeImportacao("importacao")]);

        AtoAutorizadoDaBanca ato = Ato(fase, etapa)!;

        ato.Vinculos.EtapaId.Should().BeNull();
        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
    }

    [Fact(DisplayName = "A declaração de outra etapa não muda a unidade das bancas desta")]
    public void BancaDaEtapa_DeclaracaoEmOutraEtapa_DecideNaDaFase()
    {
        EtapaProcesso etapa = EtapaDaNota(Fase, BancaDeImportacaoNaEtapa("importacao_da_etapa"));
        EtapaProcesso outra = Etapa("analise", "ANALISE", false, Fase, []);
        outra.DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);

        Ato(FaseQueConfirmaOInep(Fase, 1, 2026, []), etapa, outra)!.Fase.UnidadeId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
    }

    private static AtoAutorizadoDaBanca? Ato(FaseCronograma fase, EtapaProcesso etapa, params EtapaProcesso[] outras) =>
        AtoAutorizadoDaBanca.DaConsultaAoInep(Guid.CreateVersion7(), Configuracao([fase], [etapa, .. outras]), etapa.Id);
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class PapelDaBancaNaConferenciaTests
{
    [Theory]
    [InlineData(CaraterEtapa.Conferencia, PapelDaBanca.AvaliaOMerito, true)]
    [InlineData(CaraterEtapa.Conferencia, PapelDaBanca.ConfereEPedeReenvio, false)]
    [InlineData(CaraterEtapa.Classificatoria, PapelDaBanca.ConfereEPedeReenvio, false)]
    public void Papel_CaraterETipo_ConfereSomenteNaConferencia(CaraterEtapa carater, PapelDaBanca papel, bool recusado)
    {
        FieldError? erro = ConferenciaDaDeclaracaoDaEtapa.PapelDaBancaNaEtapa(carater, Tipo(papel), "bancas[0].tipoBancaId");
        (erro is not null).Should().Be(recusado);
        if (erro is not null) erro.Error.Code.Should().Be(BancaErrorCodes.PapelIncompativelComEtapaDeConferencia);
    }

    [Fact]
    public void Leitura_DuasBancasIncompativeis_AcumulaNaOrdemComPonteiros()
    {
        ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> lidas = LeituraDasBancasDaEtapa.Ler([new(0, "a", "TIPO", [], null, ModalidadesDaConvocacao: ["AC"]), new(1, "b", "TIPO", [], null, ModalidadesDaConvocacao: ["AC"])], Cadastros(), CaraterEtapa.Conferencia);
        lidas.Recusas.Select(r => (PonteiroNoDocumento.Converter($"etapas[0].{r.Campo}", OrigemNoDocumento.Identidade), r.Erro.Code))
            .Should().Equal(("/etapas/0/bancas/0/tipoBancaCodigo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia),
                ("/etapas/0/bancas/1/tipoBancaCodigo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia));
    }

    [Fact]
    public void Leitura_TipoDesconhecido_NaoSuspendeComparacaoDaOutraBanca()
    {
        ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> lidas =
            LeituraDasBancasDaEtapa.Ler([new(0, "a", "DESCONHECIDO", [], null, ModalidadesDaConvocacao: ["AC"]), new(1, "b", "TIPO", [], null, ModalidadesDaConvocacao: ["AC"])], Cadastros(), CaraterEtapa.Conferencia);
        lidas.Recusas.Select(r => r.Erro.Code).Should().Equal("EtapaProcesso.TipoBancaNaoEncontradoOuInativo", BancaErrorCodes.PapelIncompativelComEtapaDeConferencia);
    }

    [Fact]
    public void Leitura_CaraterRecusado_NaoComparaPapel()
    {
        ValorLido<IReadOnlyList<(BancaDaEtapa Item, int PosicaoNoDocumento, ConferenciaDaBancaDeclarada Conferencia)>> lidas =
            LeituraDasBancasDaEtapa.Ler([new(0, "a", "TIPO", [], null, ModalidadesDaConvocacao: ["AC"])], Cadastros(), null);
        lidas.Recusas.Should().BeEmpty();
    }

    private static TipoDeBancaCopiado Tipo(PapelDaBanca papel) =>
        new(new Guid("00000000-0000-0000-0000-000000000001"), TipoDeBanca.CorrecaoDeRedacoes, "Correção", papel, false, false, []);

    private static CadastrosCitadosNoDocumento Cadastros() => new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
    {
        VagasEExigencias = DocumentoLidoDeTeste.Cadastros().VagasEExigencias,
        TiposDeBanca = new Dictionary<string, TipoDeBancaCopiado> { ["TIPO"] = Tipo(PapelDaBanca.AvaliaOMerito) },
    };
}

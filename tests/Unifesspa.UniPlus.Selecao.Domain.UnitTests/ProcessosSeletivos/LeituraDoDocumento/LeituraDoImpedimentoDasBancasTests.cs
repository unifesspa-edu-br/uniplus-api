namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDoImpedimentoDasBancasTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ler_ImpedimentoDeclarado_RepassaOValor(bool impedimento)
    {
        DeclaracoesDaBancaLidas declaracoes = Ler(impedimento);

        declaracoes.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
        declaracoes.Recusas.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AplicarEm_BancaDaFase_GravaOImpedimento(bool impedimento)
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), []);
        banca.DeclararImpedimentoDeQuemAvaliou(!impedimento);

        Ler(impedimento).AplicarEm(banca);

        banca.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AplicarEm_BancaDaEtapa_GravaOImpedimento(bool impedimento)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        banca.DeclararImpedimentoDeQuemAvaliou(!impedimento);

        Ler(impedimento).AplicarEm(banca);

        banca.ImpedeQuemAvaliouDeJulgarORecurso.Should().Be(impedimento);
    }

    private static DeclaracoesDaBancaLidas Ler(bool impedimento)
    {
        BancaNoDocumento banca = new(0, "banca", "ENTREVISTA", [], null, ModalidadesDaConvocacao: ["AC"], ImpedeQuemAvaliouDeJulgarORecurso: impedimento);
        return DeclaracoesDaBancaLidas.Ler(banca, DocumentoLidoDeTeste.Cadastros(), "bancas", "banca");
    }
}

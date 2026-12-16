namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>Documento declara as modalidades lidas; ausência, lista vazia e erros de leitura deixam a banca de fora.</summary>
public sealed class LeituraDasModalidadesDasBancasTests
{
    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static BancaNoDocumento Com(IReadOnlyList<string>? modalidades) =>
        Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ModalidadesDaConvocacao = modalidades };

    private static IdentificacaoECronogramaLidos Ler(IReadOnlyList<string>? modalidades) =>
        IdentificacaoECronogramaLidos.Ler(new(Identificacao(), [FaseCom(Com(modalidades))]), Cadastros("AC", "AC_PCD"));

    [Fact(DisplayName = "O campo ausente recusa a banca no campo das modalidades")]
    public void Ausente_RecusaABanca()
    {
        IdentificacaoECronogramaLidos lidos = Ler(null);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria));
    }

    [Fact(DisplayName = "A lista lida declara essas modalidades")]
    public void Lista_Declara()
    {
        ConferenciaDaBancaDeclarada banca = Ler(["AC_PCD", "AC"]).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value);

        banca.Modalidades!.Select(static m => m.Codigo).Should().BeEquivalentTo("AC", "AC_PCD");
    }

    [Fact(DisplayName = "A lista vazia recusa a banca no campo das modalidades")]
    public void Vazia_RecusaABanca()
    {
        IdentificacaoECronogramaLidos lidos = Ler([]);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao", BancaErrorCodes.ModalidadeDaConvocacaoObrigatoria));
    }

    [Fact(DisplayName = "Código desconhecido e repetido deixam a banca de fora e acumulam na ordem do documento")]
    public void Recusas_AcumulamEDeixamABancaDeFora()
    {
        IdentificacaoECronogramaLidos lidos = Ler(["XX", "AC", "AC"]);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao/0", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida),
            ("/cronograma/fases/0/bancasRequeridas/0/modalidadesDaConvocacao/2", BancaErrorCodes.ModalidadeDaConvocacaoRepetida));
    }
}

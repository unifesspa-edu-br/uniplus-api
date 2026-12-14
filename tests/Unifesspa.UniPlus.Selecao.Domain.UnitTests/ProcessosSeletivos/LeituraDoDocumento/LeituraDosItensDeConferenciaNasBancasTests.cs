namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>Documento sem itens não declara; com itens, grava na ordem lida, ; recusa deixa só a banca de fora.</summary>
public sealed class LeituraDosItensDeConferenciaNasBancasTests
{
    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static ItemDeConferenciaDeclarado Item(string? chave, string? texto = "Verificar.") => new(chave, texto);

    private static IdentificacaoECronogramaLidos Ler(IReadOnlyList<ItemDeConferenciaDeclarado>? itens) =>
        IdentificacaoECronogramaLidos.Ler(
            new(Identificacao(), [FaseCom(Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ItensDeConferencia = itens })]), Cadastros("AC", "AC_PCD"));

    [Fact(DisplayName = "O campo ausente não declara itens")]
    public void Ausente_SemItens() =>
        Ler(null).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value).Itens.Should().BeEmpty();

    [Fact(DisplayName = "Os itens lidos ficam na ordem do documento")]
    public void Itens_NaOrdemDoDocumento()
    {
        ConferenciaDaBancaDeclarada banca = Ler([Item("b"), Item("a", "Outro."), Item("c")]).Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value);

        banca.Itens.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("b", 1), ("a", 2), ("c", 3));
    }

    [Fact(DisplayName = "Chave repetida, e texto longo deixam a banca de fora e acumulam com o ponteiro de cada item")]
    public void Recusas_AcumulamEDeixamABancaDeFora()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item("a", new string('x', 501)), Item("a")]);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/texto", DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/1/chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida));
    }
}

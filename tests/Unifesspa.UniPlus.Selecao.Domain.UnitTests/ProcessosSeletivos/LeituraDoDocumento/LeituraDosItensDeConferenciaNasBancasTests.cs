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

/// <summary>Documento sem itens não declara; com itens, grava na ordem lida, com as modalidades do cadastro; recusa deixa só a banca de fora.</summary>
public sealed class LeituraDosItensDeConferenciaNasBancasTests
{
    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static ItemDeConferenciaDeclarado Item(string? chave, string? texto = "Verificar.", IReadOnlyList<string>? modalidades = null) => new(chave, texto, modalidades);

    private static IdentificacaoECronogramaLidos Ler(IReadOnlyList<ItemDeConferenciaDeclarado>? itens) =>
        IdentificacaoECronogramaLidos.Ler(
            new(Identificacao(), [FaseCom(Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ItensDeConferencia = itens })]), Cadastros("AC", "AC_PCD"));

    [Fact(DisplayName = "O campo ausente não declara itens")]
    public void Ausente_SemItens() =>
        Ler(null).Cronograma.CronogramaFases.Single().BancasRequeridas.Single().ItensDeConferencia.Should().BeEmpty();

    [Fact(DisplayName = "Os itens lidos ficam na ordem do documento, com a modalidade copiada do cadastro quando declarada")]
    public void Itens_NaOrdemDoDocumento()
    {
        BancaRequerida banca = Ler([Item("b"), Item("a", "Outro.", ["AC"]), Item("c", modalidades: [])]).Cronograma.CronogramaFases.Single().BancasRequeridas.Single();

        banca.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao, item.FiltroDeModalidadesDeclarado)).Should().Equal(("b", 1, false), ("a", 2, true), ("c", 3, true));
        banca.ItensDeConferencia.Single(static item => item.Chave.Valor == "a").ModalidadesDaConvocacao.Single().Codigo.Should().Be("AC");
    }

    [Fact(DisplayName = "Chave repetida, texto longo e código desconhecido deixam a banca de fora e acumulam com o ponteiro de cada item")]
    public void Recusas_AcumulamEDeixamABancaDeFora()
    {
        IdentificacaoECronogramaLidos lidos = Ler([Item("a", new string('x', 501)), Item("a", modalidades: ["XX"])]);

        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
        PartesRecusadas(lidos).Should().Equal(
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/texto", DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/1/chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida),
            ("/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/1/modalidadesDaConvocacao/0", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida));
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>Documento sem o campo não declara; com o campo, declara o que foi lido, inclusive a lista vazia; recusa deixa só a banca de fora.</summary>
public sealed class LeituraDasModalidadesDasBancasTests
{
    private static FaseNoDocumento FaseCom(params BancaNoDocumento[] bancas) => Fase(0, "recurso", "RECURSO") with { Bancas = bancas };

    private static BancaNoDocumento Com(IReadOnlyList<string>? modalidades) =>
        Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ModalidadesDaConvocacao = modalidades };

    private static IdentificacaoECronogramaLidos Ler(IReadOnlyList<string>? modalidades) =>
        IdentificacaoECronogramaLidos.Ler(new(Identificacao(), [FaseCom(Com(modalidades))]), Cadastros("AC", "AC_PCD"));

    [Fact(DisplayName = "O campo ausente não declara modalidades")]
    public void Ausente_NaoDeclara()
    {
        BancaRequerida banca = Ler(null).Cronograma.CronogramaFases.Single().BancasRequeridas.Single();

        banca.FiltroDeModalidadesDeclarado.Should().BeFalse();
        banca.ModalidadesDaConvocacao.Should().BeEmpty();
    }

    [Fact(DisplayName = "A lista lida declara essas modalidades")]
    public void Lista_Declara()
    {
        BancaRequerida banca = Ler(["AC_PCD", "AC"]).Cronograma.CronogramaFases.Single().BancasRequeridas.Single();

        banca.FiltroDeModalidadesDeclarado.Should().BeTrue();
        banca.ModalidadesDaConvocacao.Select(static m => m.Codigo).Should().BeEquivalentTo("AC", "AC_PCD");
    }

    [Fact(DisplayName = "A lista vazia declara nenhuma modalidade, diferente de ausente")]
    public void Vazia_DeclaraNenhuma()
    {
        BancaRequerida banca = Ler([]).Cronograma.CronogramaFases.Single().BancasRequeridas.Single();

        banca.FiltroDeModalidadesDeclarado.Should().BeTrue();
        banca.ModalidadesDaConvocacao.Should().BeEmpty();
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

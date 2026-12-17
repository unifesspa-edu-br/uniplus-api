namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class AssinantesDaFaseLidaTests
{
    [Fact]
    public void Ler_ListaComRepeticao_ConservaValoresEOrdem()
    {
        FaseNoDocumento fase = Fase(0, "fase") with { Assinantes = [" conta-b ", "conta-a", " conta-b "] };
        FaseCronograma lida = LeituraDasFases.Ler([fase], Cadastros()).Fases.Single();

        lida.Assinantes!.Codigos.Should().Equal(" conta-b ", "conta-a", " conta-b ");
    }

    [Fact]
    public void Ler_ListaVazia_EquivaleAAusencia()
    {
        FaseNoDocumento fase = Fase(0, "fase") with { Assinantes = [] };
        LeituraDasFases.Ler([fase], Cadastros()).Fases.Single().Assinantes.Should().BeNull();
    }

    [Fact]
    public void AtualizarDe_ListaSubstituidaERetirada_PreservaIdentidade()
    {
        FaseCronograma original = LeituraDasFases.Ler([Fase(0, "fase")], Cadastros()).Fases.Single();
        FaseCronograma nova = LeituraDasFases.Ler([Fase(0, "fase") with { Assinantes = ["conta-b", "conta-a"] }], Cadastros()).Fases.Single();
        Guid id = original.Id;
        original.AtualizarDe(nova, []);
        original.Assinantes!.Codigos.Should().Equal("conta-b", "conta-a");
        original.AtualizarDe(LeituraDasFases.Ler([Fase(0, "fase")], Cadastros()).Fases.Single(), []);
        original.Assinantes.Should().BeNull();
        original.Id.Should().Be(id);
    }
}

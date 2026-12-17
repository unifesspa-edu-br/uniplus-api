namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class AssinantesDasFasesAplicadosTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_AssinantesAlterados_PreservaIdentidadeChaveEPosicaoDaFase()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma fase = processo.CronogramaFases[0];
        Guid identidade = fase.Id;
        string chave = fase.Chave.Valor;
        Aplicar(processo, fase, ["conta_a", "conta_b"]);
        processo.CronogramaFases[0].Should().BeSameAs(fase);
        fase.Id.Should().Be(identidade);
        fase.Chave.Valor.Should().Be(chave);
        fase.Assinantes!.Codigos.Should().Equal("conta_a", "conta_b");
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_Retirada_DeixaFaseSemAssinantes()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma fase = processo.CronogramaFases[0];
        fase.DefinirAssinantes(["conta_a"]);
        Aplicar(processo, fase, null);
        fase.Assinantes.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_OrdemAlterada_GravaNovaOrdem()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma fase = processo.CronogramaFases[0];
        fase.DefinirAssinantes(["conta_a", "conta_b"]);
        Aplicar(processo, fase, ["conta_b", "conta_a"]);
        fase.Assinantes!.Codigos.Should().Equal("conta_b", "conta_a");
    }

    private static void Aplicar(ProcessoSeletivo processo, FaseCronograma fase, IReadOnlyList<string>? codigos) =>
        processo.AplicarDocumentoDaRetificacao(new(new([], []), null) { AssinantesDasFases = new([new(fase.Chave.Valor, codigos)]) }).IsSuccess.Should().BeTrue();
}

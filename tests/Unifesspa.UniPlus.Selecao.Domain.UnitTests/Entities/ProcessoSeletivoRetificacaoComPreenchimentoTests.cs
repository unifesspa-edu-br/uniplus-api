namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;

public sealed class ProcessoSeletivoRetificacaoComPreenchimentoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_ComPreenchimento_SubstituiRemanejamentoAntigo()
    {
        ProcessoSeletivo processo = PublicadoComRemanejamentoAntigoEPreenchimento();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        PreenchimentoDasVagas preenchimento = NovoPreenchimento();
        processo.Cascata.Should().NotBeNull();
        processo.AplicarDocumentoDaRetificacao(Plano(preenchimento)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().BeSameAs(preenchimento);
        processo.Preenchimento.Should().NotBeSameAs(anterior);
        processo.Cascata.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemPreenchimento_PreservaRemanejamentoAntigoEPreenchimento()
    {
        ProcessoSeletivo processo = PublicadoComRemanejamentoAntigoEPreenchimento();
        ConfiguracaoCascataRemanejamento? remanejamentoAntigo = processo.Cascata;
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.AplicarDocumentoDaRetificacao(Plano(null)).IsSuccess.Should().BeTrue();
        processo.Cascata.Should().BeSameAs(remanejamentoAntigo);
        processo.Preenchimento.Should().BeSameAs(anterior);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemPreenchimento_PreservaPreenchimentoAnterior()
    {
        ProcessoSeletivo processo = PublicadoComRemanejamentoAntigoEPreenchimento();
        processo.AplicarDocumentoDaRetificacao(Plano(NovoPreenchimento())).IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.AplicarDocumentoDaRetificacao(Plano(null)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().BeSameAs(anterior);
        processo.Cascata.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_ComPreenchimento_PreservaVagasEModalidades()
    {
        ProcessoSeletivo processo = PublicadoComRemanejamentoAntigoEPreenchimento();
        ConfiguracaoDistribuicaoVagas[] vagas = [.. processo.DistribuicaoVagas];
        ModalidadeSelecionada[] modalidades = [.. vagas.SelectMany(vaga => vaga.Modalidades)];
        processo.AplicarDocumentoDaRetificacao(Plano(NovoPreenchimento())).IsSuccess.Should().BeTrue();
        processo.DistribuicaoVagas.Should().Equal(vagas);
        processo.DistribuicaoVagas.SelectMany(vaga => vaga.Modalidades).Should().Equal(modalidades);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_EmRascunho_RecusaPreenchimento()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        Result resultado = processo.AplicarDocumentoDaRetificacao(Plano(NovoPreenchimento()));
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.TransicaoInvalida");
        processo.Preenchimento.Should().BeSameAs(anterior);
    }

    private static PlanoDaRetificacao Plano(PreenchimentoDasVagas? preenchimento) =>
        PlanoDaRetificacao.DosPeriodos(new([], [])) with { Preenchimento = preenchimento };

    private static ProcessoSeletivo PublicadoComRemanejamentoAntigoEPreenchimento()
    {
        ProcessoSeletivo processo = ApoioDasCotasFederaisNaConformidade.ProcessoComCotasEAcoesAfirmativas(ApoioDasCotasFederaisNaConformidade.Exige((OpcaoPelasCotasDaLei.Dado, true)));
        Result definido = processo.DefinirPreenchimentoDasVagas(RegrasDoPreenchimentoDeTeste.Federal());
        definido.IsSuccess.Should().BeTrue(string.Join(", ", definido.Errors.Select(erro => erro.Error.Code)));
        Result<VersaoConfiguracao> resultado = PublicarComDadosPadrao(processo, Relogio());
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(erro => erro.Error.Code)));
        return processo;
    }

    private static PreenchimentoDasVagas NovoPreenchimento()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd();
        return RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado).Value!;
    }
}

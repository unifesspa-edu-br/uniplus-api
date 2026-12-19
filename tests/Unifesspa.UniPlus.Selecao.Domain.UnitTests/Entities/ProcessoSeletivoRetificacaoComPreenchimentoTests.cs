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

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;

public sealed class ProcessoSeletivoRetificacaoComPreenchimentoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_ComPreenchimento_SubstituiCascata()
    {
        ProcessoSeletivo processo = PublicadoComCascataEPreenchimento();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        PreenchimentoDasVagas preenchimento = NovoPreenchimento();
        processo.Cascata.Should().NotBeNull();
        processo.AplicarDocumentoDaRetificacao(Plano(preenchimento)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().BeSameAs(preenchimento);
        processo.Preenchimento.Should().NotBeSameAs(anterior);
        processo.Cascata.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemPreenchimento_PreservaCascataEPreenchimento()
    {
        ProcessoSeletivo processo = PublicadoComCascataEPreenchimento();
        ConfiguracaoCascataRemanejamento? cascata = processo.Cascata;
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.AplicarDocumentoDaRetificacao(Plano(null)).IsSuccess.Should().BeTrue();
        processo.Cascata.Should().BeSameAs(cascata);
        processo.Preenchimento.Should().BeSameAs(anterior);
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_SemPreenchimento_PreservaPreenchimentoAnterior()
    {
        ProcessoSeletivo processo = PublicadoComCascataEPreenchimento();
        processo.AplicarDocumentoDaRetificacao(Plano(NovoPreenchimento())).IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.AplicarDocumentoDaRetificacao(Plano(null)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().BeSameAs(anterior);
        processo.Cascata.Should().BeNull();
    }

    [Fact]
    public void AplicarDocumentoDaRetificacao_ComPreenchimento_PreservaVagasEModalidades()
    {
        ProcessoSeletivo processo = PublicadoComCascataEPreenchimento();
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

    private static ProcessoSeletivo PublicadoComCascataEPreenchimento()
    {
        ProcessoSeletivo processo = ApoioDasCotasFederaisNaConformidade.ProcessoComCotasEAcoesAfirmativas(ApoioDasCotasFederaisNaConformidade.Exige((OpcaoPelasCotasDaLei.Dado, true)));
        RegraCatalogo ocupacao = RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 0);
        RegraCatalogo quadro = RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 0);
        string?[] ordem = [.. ocupacao.DeclaracaoDaRegra.GetProperty("ordem_de_ocupacao").EnumerateArray().Select(item => item.GetString())];
        LinhaDeclarada[] linhas = [.. quadro.DeclaracaoDaRegra.GetProperty("quadro_de_remanejamento").EnumerateArray()
            .Select(item => new LinhaDeclarada(item.GetProperty("modalidade").GetString(),
                item.TryGetProperty("destinos", out JsonElement destinos) ? [.. destinos.EnumerateArray().Select(destino => destino.GetString())] : null))];
        Result definido = processo.DefinirPreenchimentoDasVagas(new(new(RegraDoCatalogoCitada.De(ocupacao)),
            new(RegraDoCatalogoCitada.De(quadro)), null, ordem, linhas));
        definido.IsSuccess.Should().BeTrue(string.Join(", ", definido.Errors.Select(erro => erro.Error.Code)));
        Result<VersaoConfiguracao> resultado = PublicarComDadosPadrao(processo, Relogio());
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(erro => erro.Error.Code)));
        return processo;
    }

    private static PreenchimentoDasVagas NovoPreenchimento()
    {
        PreenchimentoDeclarado declarado = new(
            new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4))),
            new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4))), null,
            ["AC", "PCD"], [new("AC", null), new("PCD", ["AC"])]);
        return RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado).Value!;
    }
}

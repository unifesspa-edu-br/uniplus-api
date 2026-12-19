namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;

public sealed class ProcessoSeletivoPreenchimentoDasVagasTests
{
    private static PreenchimentoDeclarado Declarado(bool invertido = false) => new(
        new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4))), new(RegraDoCatalogoCitada.De(RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4))), null,
        invertido ? ["PCD", "AC"] : ["AC", "PCD"],
        invertido ? [new("PCD", ["AC"]), new("AC", null)] : [new("AC", null), new("PCD", ["AC"])]);

    private static ProcessoSeletivo ProcessoComOferta()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirDistribuicaoVagas([Oferta()], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        return processo;
    }

    [Fact]
    public void DefinirPreenchimentoDasVagas_DeclaracaoValida_GravaListasNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        processo.DefinirPreenchimentoDasVagas(Declarado(true)).IsSuccess.Should().BeTrue();
        processo.Preenchimento!.OrdemDeOcupacao.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
        processo.Preenchimento.Linhas.Select(item => item.ModalidadeCodigo).Should().Equal("PCD", "AC");
        processo.Preenchimento.Linhas[0].Destinos.Select(item => item.ModalidadeCodigo).Should().Equal("AC");
    }

    [Fact]
    public void DefinirPreenchimentoDasVagas_DeclaracaoRecusada_PreservaEstadoERecusas()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        processo.DefinirPreenchimentoDasVagas(Declarado()).IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        PreenchimentoDeclarado invalido = Declarado() with { Ocupacao = null };
        Result resultado = processo.DefinirPreenchimentoDasVagas(invalido);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDeOcupacaoObrigatoria);
        processo.Preenchimento.Should().BeSameAs(anterior);
    }

    [Fact]
    public void DefinirPreenchimentoDasVagas_SegundaDeclaracao_SubstituiIntegralmente()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        processo.DefinirPreenchimentoDasVagas(Declarado()).IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.DefinirPreenchimentoDasVagas(Declarado(true)).IsSuccess.Should().BeTrue();
        processo.Preenchimento.Should().NotBeSameAs(anterior);
        processo.Preenchimento!.Linhas.Select(linha => linha.ModalidadeCodigo).Should().Equal("PCD", "AC");
    }

    [Fact]
    public void Declaracao_PreenchimentoDefinido_ExpoePreenchimento()
    {
        ProcessoSeletivo processo = ProcessoComOferta();
        processo.DefinirPreenchimentoDasVagas(Declarado()).IsSuccess.Should().BeTrue();
        processo.Declaracao().Vagas.Preenchimento.Should().BeSameAs(processo.Preenchimento);
    }

    [Fact]
    public void DefinirPreenchimentoDasVagas_ProcessoPublicado_RecusaEdicao()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Result<VersaoConfiguracao> publicacao = processo.Publicar(new CenarioDeCongelamento
        {
            Dados = ProcessoConformeFactory.Dados(),
            Documento = new DocumentoCongelado(Encoding.UTF8.GetBytes("{\"status\":\"ok\"}"), "1.1", "canonical-json/sha256@v1", new string('a', 64)),
            AtorUsuarioContaId = "user-conta-1",
            Relogio = new RelogioFixo(),
        });
        publicacao.IsSuccess.Should().BeTrue();
        PreenchimentoDasVagas? anterior = processo.Preenchimento;
        processo.DefinirPreenchimentoDasVagas(Declarado()).Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        processo.Preenchimento.Should().BeSameAs(anterior);
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    }
}

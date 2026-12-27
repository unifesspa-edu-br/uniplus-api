namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PesosDoEnemNaRetificacaoTests
{
    [Fact]
    public void AplicarDocumentoDaRetificacao_SemAlterarClassificacao_PreservaQuadroDePesos()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoEnemLocal(
            [ApoioConformidadePublicabilidadeEstrutural.OfertaAmpla(10, ApoioConformidadePublicabilidadeEstrutural.GrupoTecnologica)]);
        ApoioConformidadePublicabilidadeEstrutural.Publicar(processo).IsSuccess.Should().BeTrue();
        GrupoPesoAreaEnemCongelado novo = QuadroPesoAreaEnemDeTeste.Grupo("HUMANISTICA_I", "Humanística I", 4m);

        processo.AplicarDocumentoDaRetificacao(new(new([], []), null)).IsSuccess.Should().BeTrue();

        processo.Classificacao!.QuadroPesoAreaEnem.Single(g => g.GrupoAreaEnem.Codigo == "HUMANISTICA_I")
            .Areas.Single(a => a.Codigo == "LINGUAGENS").Peso.Should().Be(3m).And.NotBe(novo.Areas.Single(a => a.Codigo == "LINGUAGENS").Peso);
    }

    [Fact]
    public void Conferir_ResolucaoDosPesosComResultadoPublicado_Recusa()
    {
        const string campo = "/classificacao/resolucaoPesoAreaEnem";
        AlteracoesDoDocumento alteracoes = new([new("/classificacao", null, "resolucaoPesoAreaEnem", campo, TipoDaAlteracao.CampoAlterado)]);

        FieldError recusa = AlteracoesAceitasNaRetificacao.Conferir(alteracoes, situacao: new(false, true, true)).Should().ContainSingle().Which;

        recusa.Field.Should().Be(campo);
        recusa.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoDePendenciasIndependentesTests
{
    [Fact]
    public void Publicar_TresPendenciasIndependentes_DevolveTodasSemCriarVersao()
    {
        ProcessoSeletivo processo = ProcessoComPendencias();
        Result<VersaoConfiguracao> resultado = ApoioConformidadePublicabilidadeEstrutural.Publicar(processo);
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code, recusa.Error.Message)).Should().Equal(
            ("formularios", "ProcessoSeletivo.DadoColetadoSemValoresOfertados", "O dado 'CONDICAO_ATENDIMENTO' é coletável, mas o processo não declara nenhuma opção para ele."),
            ("formularios", FormularioProcessoErrorCodes.SemFase, "O formulário ainda não declara a fase em que é respondido."),
            ("formularios", FormularioProcessoErrorCodes.ItemForaDeSecao, "O item 'DADO_A' precisa estar numa seção do formulário; escolha uma seção existente."));
        resultado.IsFailure.Should().BeTrue();
        resultado.Value.Should().BeNull();
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
        processo.DomainEvents.OfType<Domain.Events.ProcessoPublicadoEvent>().Should().BeEmpty();
    }

    private static ProcessoSeletivo ProcessoComPendencias()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        int ordem = FormularioDeTeste.PrimeiraOrdemDeInscricao;
        DadoColetado escolha = DadoColetadoDeTeste.Coletando("CONDICAO_ATENDIMENTO", ordem)
            .DoTipo(TipoDeCampo.EscolhaMultipla).NaSecao(FormularioDeTeste.Secao).Construir();
        DadoColetado item = DadoColetadoDeTeste.Coletando("DADO_A", ordem + 1).Construir();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao,
            [escolha, item, .. FormularioDeTeste.DadosBasicos()]).IsSuccess.Should().BeTrue();
        processo.DefinirFormulario(PapelDoFormularioDeTeste.Habilitacao, null, null,
            FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).IsSuccess.Should().BeTrue();
        return processo;
    }
}

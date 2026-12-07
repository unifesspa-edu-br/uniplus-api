namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// O item e o termo de um formulário citam dados coletados por outro: a citação precisa de um produtor no
/// processo, e a inscrição não perde o dado que outro formulário cita.
/// </summary>
public sealed class CitacoesEntreFormulariosTests
{
    [Fact(DisplayName = "Item de outro formulário cita dado da inscrição; dado que nenhum dos dois coleta é recusado")]
    public void OutroFormulario_CitaDadoDaInscricao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();

        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE_RENDA", 0, "TEM_RENDA")])
            .IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE_RENDA", 0, "TEM_BOLSA")])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "A inscrição não perde dado que um item de outro formulário cita")]
    public void Inscricao_NaoPerdeDadoCitadoPorOutroFormulario()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCita("COMPROVANTE_RENDA", 0, "TEM_RENDA")])
            .IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("COR_RACA", 0)])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "Item cita derivado cujas dependências são anteriores; derivado de campo posterior é recusado")]
    public void Item_CitaDerivado_PelasDependencias()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_RENDA")]).IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("TEM_RENDA", 0), ItemQueCitaODerivado(1)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([ItemQueCitaODerivado(0), Item("TEM_RENDA", 1)])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact(DisplayName = "A publicação recusa item que cita derivado redefinido sobre campo posterior")]
    public void Publicacao_DerivacaoMudaDepoisDaCitacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_RENDA")]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("TEM_RENDA", 0), ItemQueCitaODerivado(1), Item("TEM_BOLSA", 2)])
            .IsSuccess.Should().BeTrue();
        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo).Should().BeNull();

        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_BOLSA")]).IsSuccess.Should().BeTrue();

        CondicoesParaRegistrarConfiguracaoDeTeste.PrimeiraCausa(processo)!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoPosterior);
    }

    [Fact(DisplayName = "Termo cita os campos do próprio formulário e os da inscrição, nunca os de outro formulário")]
    public void Termo_CitaSoOQueOFormularioConhece()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [Item("COMPROVANTE_RENDA", 0)]).IsSuccess.Should().BeTrue();

        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("TEM_RENDA"), TermoQueCita("COMPROVANTE_RENDA", 1)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Inscricao, [TermoQueCita("COMPROVANTE_RENDA")])
            .Errors.Should().ContainSingle().Which.Should().BeEquivalentTo(new
            {
                Field = "termos[0].exibicao[0][0].codigoDoDado",
                Error = new { Code = GrafoFormularioErrorCodes.CitaDadoNaoConhecido },
            });
    }

    [Fact(DisplayName = "A inscrição não perde dado que um termo de outro formulário cita")]
    public void Inscricao_NaoPerdeDadoCitadoPorTermoDeOutroFormulario()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("TEM_RENDA")])
            .IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("COR_RACA", 0)])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "Citação de outro formulário que já era inválida não trava a edição da inscrição")]
    public void Inscricao_CitacaoJaInvalidaEmOutroFormulario_NaoTravaAEdicao()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_RENDA")]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(
                PapelDoFormularioDeTeste.Habilitacao, [ItemQueCitaODerivado(0), Item("COMPROVANTE_RENDA", 1)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("COMPROVANTE_RENDA")]).IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("TEM_RENDA", 0), Item("COR_RACA", 1)])
            .IsSuccess.Should().BeTrue("a troca da inscrição não tira nada que a habilitação conhecia");
    }

    [Fact(DisplayName = "Redefinir a inscrição mantendo o dado citado por outro formulário é aceito")]
    public void Inscricao_MantemDadoCitadoPorOutroFormulario_Aceita()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("TEM_RENDA")])
            .IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("TEM_RENDA", 0), Item("COR_RACA", 1)])
            .IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Citação que a troca da inscrição invalida é recusada mesmo com outra citação já inválida no formulário")]
    public void Inscricao_InvalidaCitacaoComOutraJaInvalida_Recusa()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_RENDA")]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(
                PapelDoFormularioDeTeste.Habilitacao, [ItemQueCitaODerivado(0), Item("COMPROVANTE_RENDA", 1)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("TEM_RENDA")])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("COMPROVANTE_RENDA")]).IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("COR_RACA", 0)])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    [Fact(DisplayName = "Remover da inscrição o dado citado por um item é recusado mesmo que outra citação do item já seja inválida")]
    public void Inscricao_ComparaCadaCitacaoDoItem()
    {
        ProcessoSeletivo processo = ComHabilitacao();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("TEM_RENDA")]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item("TEM_RENDA", 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Habilitacao, [ItemQueCitaOsDois(), Item("COMPROVANTE_RENDA", 1)])
            .IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([DerivadoQueDependeDe("COMPROVANTE_RENDA")]).IsSuccess.Should().BeTrue();

        processo.DefinirItens([Item("COR_RACA", 0)])
            .Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
    }

    private static DadoColetado ItemQueCitaOsDois() =>
        DadoColetadoDeTeste.Coletando("CONCORRER_EP", 0)
            .ComRotulo("Concorrer")
            .ExibidoQuando(ExibicaoDeTeste.QuandoTodas(("REGIME_DE_VAGA", Operador.Igual, "AC"), ("TEM_RENDA", Operador.Igual, true)))
            .NaSecao(FormularioDeTeste.Secao)
            .Construir();
}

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

/// <summary>
/// O formulário de inscrição coleta o conjunto básico do candidato: nasce com ele, e a publicação e a retificação
/// reconferem e recopiam o conjunto como o código o define, sem recusar a falta de um dado básico.
/// </summary>
public sealed class ConjuntoBasicoNoFormularioDeInscricaoTests
{
    [Theory(DisplayName = "O formulário de inscrição nasce com os dados básicos, e uma seção já pode citá-los")]
    [InlineData(true)]
    [InlineData(false)]
    public void DefinirFormulario_CriacaoComOsDadosBasicos_SecaoCitaDadoBasico(bool comOsDadosBasicos)
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Guid? fase = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId;
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();
        IReadOnlyList<PaginaDoFormulario> paginas = PaginasComSecaoDeRevalidacao();

        Result resultado = processo.DefinirFormulario(
            PapelDoFormularioDeTeste.Inscricao, fase, null, paginas, comOsDadosBasicos ? FormularioDeTeste.DadosBasicos() : null);

        ConferirDadosBasicos(processo, resultado, comOsDadosBasicos);
    }

    [Fact(DisplayName = "Criar a inscrição quando outro formulário coleta um dado básico é recusado, e a recusa orienta")]
    public void DefinirFormulario_DadoBasicoEmOutroFormulario_RecusaOrientando()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Guid? fase = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.FaseId;
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Inscricao).IsSuccess.Should().BeTrue();
        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando("EMAIL", 0).ComRotulo("E-mail").DeTexto("EMAIL").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir()],
            papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        Result resultado = processo.DefinirFormulario(
            PapelDoFormularioDeTeste.Inscricao, fase, null, FormularioDeTeste.Paginas(), FormularioDeTeste.DadosBasicos());

        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal((DadoColetadoErrorCodes.DadoDuplicado, null));
        resultado.Errors[0].Error.Message.Should().Contain("dados básicos").And.Contain("HABILITACAO");
    }

    private static IReadOnlyList<PaginaDoFormulario> PaginasComSecaoDeRevalidacao()
    {
        PredicadoDnf estrangeiro = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar("NACIONALIDADE", Operador.Igual, JsonSerializer.SerializeToElement("ESTRANGEIRO")).Value!)]).Value!;
        IReadOnlyList<PaginaDoFormulario> paginas =
        [
            FormularioDeTeste.Paginas()[0],
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVALIDACAO", 1, TipoPaginaFormulario.Secao, null), "Revalidação", null, null, estrangeiro).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 2, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
        ];
        return paginas;
    }


    private static void ConferirDadosBasicos(ProcessoSeletivo processo, Result resultado, bool comOsDadosBasicos)
    {
        if (comOsDadosBasicos)
        {
            resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
            processo.DadosColetados.Select(static f => f.DadoCodigo).Should().BeEquivalentTo(ConjuntoBasicoDaInscricao.Dados);
        }
        else
        {
            resultado.Error!.Code.Should().Be(GrafoFormularioErrorCodes.CitaDadoNaoConhecido);
            processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao).Should().BeNull("a recusa não cria o formulário pela metade");
        }
    }

}

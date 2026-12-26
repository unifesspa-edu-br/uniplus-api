namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A habilitação com dois formulários obrigatórios: o da família, só para a baixa renda, e um complemento, cuja pergunta só aparece para
/// quem declarou, na inscrição, que é trabalhador rural.
/// </summary>
internal static class ProcessoComDoisFormulariosNaHabilitacaoDeTeste
{
    internal const string Complemento = "COMPLEMENTO_DA_HABILITACAO";
    internal const string PerguntaDaInscricao = "TRABALHADOR_RURAL";
    internal const string PerguntaDoComplemento = "PESCADOR_ARTESANAL";

    internal static ProcessoSeletivo Montar(string nome)
    {
        ProcessoSeletivo processo = ProcessoComHabilitacaoDeTeste.Novo(nome, NaInscricao());
        Guid fase = ProcessoComHabilitacaoDeTeste.AcrescentarHabilitacao(processo, ordem: 2);
        ProcessoComHabilitacaoDeTeste.DefinirFormularioDaHabilitacao(processo, fase);
        processo.DefinirFormularioSemConjuntoBasico(Complemento, fase, obrigatorio: true);
        Result definidos = processo.DefinirDadosColetados(
            FormulariosDoProcessoDeTeste.Codigo(Complemento), [NoComplemento()], ProcessoComHabilitacaoDeTeste.CatalogoComAModalidadeDaConvocacao);
        definidos.IsSuccess.Should().BeTrue(string.Join(" | ", definidos.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        return processo;
    }

    /// <summary>Os mesmos dois formulários, em que só o da família pede documentos.</summary>
    internal static ProcessoSeletivo MontarComDocumentos(string nome)
    {
        ProcessoSeletivo processo = Montar(nome);
        Guid fase = processo.CronogramaFases.Single(static f => f.Chave.Valor == ProcessoComHabilitacaoDeTeste.FaseDaChamada).Id;
        ProcessoComHabilitacaoDeTeste.DefinirDocumentos(processo, fase);
        return processo;
    }

    private static DadoColetado NaInscricao() => DadoColetadoDeTeste.Coletando(PerguntaDaInscricao, 1)
        .ComRotulo("Você é trabalhador rural?")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();

    private static DadoColetado NoComplemento() => DadoColetadoDeTeste.Coletando(PerguntaDoComplemento, 0)
        .ComRotulo("Você é pescador artesanal?")
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(ExibicaoDeTeste.Quando(PerguntaDaInscricao, Operador.Igual, true))
        .NaSecao(FormularioDeTeste.Secao)
        .Construir();
}

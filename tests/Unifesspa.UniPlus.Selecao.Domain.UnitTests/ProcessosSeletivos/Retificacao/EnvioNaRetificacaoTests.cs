namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class EnvioNaRetificacaoTests
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    [InlineData(false, null)]
    public void AplicarDocumentoDaRetificacao_OpcaoAlterada_AtualizaFormulario(bool anterior, bool? enviado)
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FormularioProcesso formulario = FormularioDeTeste.DaInscricao(processo);
        formulario.DeclararEnvioComOCadastroEmAnalise(anterior);
        DeclaracoesDoDocumento documento = new(new(null, null, null, null, null, null, null), [])
        { Formularios = [new(0, formulario.Codigo.Valor, null) { PermiteEnviarComOCadastroEmAnalise = enviado }, new(1, HomologacaoDasInscricoesDeTeste.FormularioDoRecurso, null)] };
        FormulariosDaRetificacao mudanca = FormulariosDaRetificacao.De(documento, processo.Declaracao());
        Result resultado = processo.AplicarDocumentoDaRetificacao(PlanoDaRetificacao.DosPeriodos(new([], [])) with { Formularios = mudanca });
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        formulario.PermiteEnviarComOCadastroEmAnalise.Should().Be(enviado);
    }
}

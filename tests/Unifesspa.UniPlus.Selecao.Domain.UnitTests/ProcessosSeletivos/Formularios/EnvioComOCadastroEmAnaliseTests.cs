namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnvioComOCadastroEmAnaliseTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void DeclararEnvioComOCadastroEmAnalise_ValorInformado_GravaDeclaracao(bool? permite)
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        formulario.DeclararEnvioComOCadastroEmAnalise(true);

        formulario.DeclararEnvioComOCadastroEmAnalise(permite);

        formulario.PermiteEnviarComOCadastroEmAnalise.Should().Be(permite);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void AtualizarPartes_FormularioGravado_CopiaDeclaracao(bool? permite)
    {
        FormularioProcesso existente = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso novo = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        existente.DeclararEnvioComOCadastroEmAnalise(true);
        PlanoDoFormulario plano = new(novo, existente, new());
        plano.DeclararEnvio(new(null, null, PermiteEnviarComOCadastroEmAnalise: permite));

        plano.AtualizarPartes();

        existente.PermiteEnviarComOCadastroEmAnalise.Should().Be(permite);
        existente.ComOConteudoDe(novo).PermiteEnviarComOCadastroEmAnalise.Should().Be(permite);
    }
}

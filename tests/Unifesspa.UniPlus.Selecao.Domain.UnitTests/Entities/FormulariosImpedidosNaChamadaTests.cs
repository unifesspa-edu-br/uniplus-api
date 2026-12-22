namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class FormulariosImpedidosNaChamadaTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(5);
    private static readonly DateTimeOffset Publicacao = Inicio.AddDays(-1);

    private static readonly JanelaDeTempo Periodo = new(Inicio, Fim);

    [Fact(DisplayName = "Formulário obrigatório sem data própria não impede a chamada")]
    public void Listar_SemPrazoProprio_NaoImpede()
    {
        (FormularioProcesso formulario, Guid faseId) = Obrigatorio(prazo: null);

        FormulariosImpedidosNaChamada.Listar([formulario], faseId, Periodo, Publicacao).Should().BeEmpty();
    }

    [Theory(DisplayName = "Fim próprio que não deixa prazo impede pelo fim")]
    [InlineData(-2)]
    [InlineData(-1)]
    [InlineData(0)]
    public void Listar_FimProprioSemPrazo_ImpedePeloFim(int diasDoInicio)
    {
        (FormularioProcesso formulario, Guid faseId) = Obrigatorio(new JanelaDeTempo(null, Inicio.AddDays(diasDoInicio)));

        FormulariosImpedidosNaChamada.Listar([formulario], faseId, Periodo, Publicacao)
            .Should().Equal(new FormularioImpedido(formulario, PeloFim: true));
    }

    [Fact(DisplayName = "Fim próprio anterior à publicação impede, mesmo posterior ao início")]
    public void Listar_FimProprioJaPassado_ImpedePeloFim()
    {
        (FormularioProcesso formulario, Guid faseId) = Obrigatorio(new JanelaDeTempo(null, Inicio.AddDays(1)));

        FormulariosImpedidosNaChamada.Listar([formulario], faseId, Periodo, Inicio.AddDays(2))
            .Should().Equal(new FormularioImpedido(formulario, PeloFim: true));
    }

    [Fact(DisplayName = "Início próprio depois do fim da chamada impede pelo início")]
    public void Listar_InicioProprioDepoisDoFim_ImpedePeloInicio()
    {
        (FormularioProcesso formulario, Guid faseId) = Obrigatorio(new JanelaDeTempo(Fim.AddDays(1), null));

        FormulariosImpedidosNaChamada.Listar([formulario], faseId, Periodo, Publicacao)
            .Should().Equal(new FormularioImpedido(formulario, PeloFim: false));
    }

    [Fact(DisplayName = "Formulário facultativo ou de outra fase não impede a chamada")]
    public void Listar_FacultativoOuDeOutraFase_NaoImpede()
    {
        (FormularioProcesso formulario, Guid faseId) = Obrigatorio(new JanelaDeTempo(null, Publicacao.AddDays(-1)));

        FormulariosImpedidosNaChamada.Listar([formulario], Guid.NewGuid(), Periodo, Publicacao).Should().BeEmpty();
        formulario.RetificarObrigatoriedade(false);
        FormulariosImpedidosNaChamada.Listar([formulario], faseId, Periodo, Publicacao).Should().BeEmpty();
    }

    private static (FormularioProcesso Formulario, Guid FaseId) Obrigatorio(JanelaDeTempo? prazo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, null);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        formulario.RetificarObrigatoriedade(true);
        formulario.DeclararPrazoDeEnvio(prazo);
        return (formulario, formulario.FaseId!.Value);
    }
}

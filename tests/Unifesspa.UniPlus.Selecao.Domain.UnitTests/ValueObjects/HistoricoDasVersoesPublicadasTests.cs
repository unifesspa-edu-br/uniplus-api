namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class HistoricoDasVersoesPublicadasTests
{
    private static readonly CodigoDoFormulario Codigo = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao);

    [Fact]
    public void Garante_AntesDaPrimeiraPublicacao_GaranteODado() =>
        HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao.Garante(Codigo, "DADO").Should().BeTrue();

    [Fact]
    public void Garante_HistoricoLido_UsaOsFatos()
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        FatoColetado item = FatoColetadoDeTeste.Coletando("DADO", 0).Construir().Em(formulario);
        FatosDasVersoesPublicadas fatos = VersoesPublicadasDeTeste.SemEixosCongelados([VersoesPublicadasDeTeste.Versao([formulario], [item])]);
        HistoricoDasVersoesPublicadas historico = HistoricoDasVersoesPublicadas.Lido(fatos);

        historico.Garante(Codigo, "DADO").Should().BeTrue();
        historico.Garante(Codigo, "AUSENTE").Should().BeFalse();
        HistoricoDasVersoesPublicadas.Lido(null).Garante(Codigo, "DADO").Should().BeTrue();
    }

    [Fact]
    public void Garante_HistoricoIlegivel_NaoGaranteODado()
    {
        DomainError falha = new("Historico.Ilegivel", "Histórico ilegível");
        HistoricoDasVersoesPublicadas historico = HistoricoDasVersoesPublicadas.Ilegivel(falha);

        historico.Garante(Codigo, "DADO").Should().BeFalse();
        historico.Falha.Should().Be(falha);
    }
    [Fact]
    public void PendenciaDeFatoJaColetadoRemovido_HistoricoIlegivel_DevolveFalha()
    {
        DomainError falha = new("Historico.Ilegivel", "Histórico ilegível");
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        PendenciasDosFormularios.PendenciaDeFatoJaColetadoRemovido(processo.Declaracao(), HistoricoDasVersoesPublicadas.Ilegivel(falha))
            .Should().Be(falha);
    }
}

namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioFormulariosDoProcesso;

/// <summary>
/// O processo que as conferências julgam: a fase de inscrição e de pedido de isenção, seguida da fase de habilitação em
/// chamadas, com os formulários gravados na ordem inscrição, isenção, habilitação, que não é a ordem ordinal dos códigos.
/// </summary>
internal sealed class ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste
{
    internal const string DadoDaInscricao = "TEM_RENDA";
    internal const string DadoDaIsencao = "PEDIDO_ISENCAO";
    internal const string DadoDaHabilitacao = "COMPROVANTE_RENDA";

    private ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste(ProcessoSeletivo processo)
    {
        Processo = processo;
    }

    internal ProcessoSeletivo Processo { get; }

    internal FaseCronograma FaseDaInscricao => Processo.CronogramaFases.Single(static fase => fase.ColetaInscricao);

    internal FaseCronograma FaseDaHabilitacao => Processo.CronogramaFases.Single(static fase => fase.OrganizadaEmChamadas);

    internal static ProcessoComFormulariosEmOrdemNaoCanonicaDeTeste Criar()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: ProcessoConformeFactory.FaseConforme(coletaSolicitacaoIsencao: true));
        processo.DefinirCronogramaFases([.. processo.CronogramaFases, FaseOrganizadaEmChamadasDeTeste.Criar(2, "HABILITACAO", "chamadas")], [], new([]))
            .IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item(DadoDaInscricao, 0)]).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item(DadoDaIsencao, 0)], PapelDoFormularioDeTeste.IsencaoTaxa).IsSuccess.Should().BeTrue();
        processo.DefinirItens([Item(DadoDaHabilitacao, 0)], PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        return new(processo);
    }
}

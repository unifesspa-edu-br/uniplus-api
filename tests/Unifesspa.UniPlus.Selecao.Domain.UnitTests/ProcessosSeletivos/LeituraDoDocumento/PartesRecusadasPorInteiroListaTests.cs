namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Xunit;

public sealed class PartesRecusadasPorInteiroListaTests
{
    [Theory]
    [InlineData("fases")]
    [InlineData("etapas")]
    public void Processo_ListaRecusadaSemPosicao_CitaListaEIndicadoresSaoCoerentes(string caminho)
    {
        FieldError causa = new("lista", new DomainError("erro", "Lista recusada."));
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new(caminho, null, null, causa), new(caminho, null, null, causa)]);
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([], origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das([], origem);
        cronograma.TemParteRecusadaNaListaDeFases.Should().Be(cronograma.FasesRecusadasPelaLeitura.Count > 0);
        etapas.TemParteRecusadaNaListaDeFases.Should().Be(etapas.FasesRecusadasPelaLeitura.Count > 0);
        etapas.LeituraRecusouEtapa.Should().Be(etapas.EtapasRecusadasPelaLeitura.Count > 0);
        FaseOuEtapaCitada[] fases = caminho == "fases" ? [FaseOuEtapaCitada.ListaDeFasesRecusada()] : [];
        FaseOuEtapaCitada[] recusadas = caminho == "etapas" ? [FaseOuEtapaCitada.ListaDeEtapasRecusada()] : [];
        cronograma.FasesRecusadasPelaLeitura.Should().Equal(fases);
        etapas.FasesRecusadasPelaLeitura.Should().Equal(fases);
        etapas.EtapasRecusadasPelaLeitura.Should().Equal(recusadas);
    }
}

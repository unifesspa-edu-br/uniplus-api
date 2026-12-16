namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ConferenciaDaBancaRecusadaTests
{
    [Fact]
    public void BancaRecusada_FicaForaDoIndiceESuspendeCobertura()
    {
        BancaNoDocumento aceita = Banca(0, "aceita", "ANALISE_RECURSOS", [], null) with { ModalidadesDaConvocacao = ["LB"] };
        BancaNoDocumento recusada = Banca(1, "recusada", "INEXISTENTE", [], null);
        FaseNoDocumento fase = Fase(0, "recurso", "RECURSO") with { Bancas = [aceita, recusada] };
        IdentificacaoECronogramaLidos lidos = IdentificacaoECronogramaLidos.Ler(Documento(fase), Cadastros("LB"));
        CronogramaDoProcesso cronograma = Cronograma(lidos);
        ConferenciasDasBancasPorChave indice = lidos.Cronograma.ConferenciasDasBancas;
        Action procurarRecusada = () => indice.Da(ChaveLocal.Criar("recusada").Value);
        procurarRecusada.Should().Throw<KeyNotFoundException>();
        cronograma.Fases.Single().ParteRecusadaEm(FaseDeclarada.ListaDasBancasRequeridas).Should().BeTrue();
        ConferenciaDasCompetenciasDasBancas.Conferir(cronograma, new EtapasDoProcesso([]), indice, new([]), ["AC"])
            .Should().ContainSingle().Which.Error.Code.Should().Be(BancaErrorCodes.ModalidadeForaDoPublico);
        ConferenciaDasCompetenciasDasBancas.Conferir(CronogramaDoProcesso.Do(lidos.Cronograma.CronogramaFases), new EtapasDoProcesso([]), indice, new([]), ["AC"]).Should().HaveCount(2);
    }
}

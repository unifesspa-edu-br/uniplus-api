namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaRetificacaoDoProcessoSeletivo;

public sealed class RetificarPeriodosDoProcessoTests
{
    private static readonly DateTimeOffset NovoFim = new(2026, 2, 15, 12, 0, 0, TimeSpan.FromHours(-3));

    [Fact(DisplayName = "Retificar os períodos mantém o Id e a chave da fase e grava o início e o fim em UTC")]
    public void RetificarPeriodos_FaseExistente_MantemIdEChaveEGravaEmUtc()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        FaseCronograma fase = processo.CronogramaFases.Single();
        (Guid id, string chave, DateTimeOffset inicio) = (fase.Id, fase.Chave.Valor, fase.Inicio!.Value);

        Result resultado = processo.AplicarDocumentoDaRetificacao(new(new([new(chave, 0, inicio, NovoFim)], []), processo.Declaracao().Exigencias));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        FaseCronograma depois = processo.CronogramaFases.Single();
        depois.Id.Should().Be(id);
        depois.Chave.Valor.Should().Be(chave);
        depois.Fim.Should().Be(NovoFim);
        depois.Fim!.Value.Offset.Should().Be(TimeSpan.Zero, "o prazo se grava em UTC");
        depois.Inicio.Should().Be(inicio);
    }

    [Fact(DisplayName = "Retificar os períodos mantém o Id da etapa e não toca nas outras partes do cronograma")]
    public void RetificarPeriodos_EtapaExistente_MantemIdENaoTocaNaFase()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        EtapaProcesso etapa = processo.Etapas[0];
        FaseCronograma fase = processo.CronogramaFases.Single();
        (Guid id, DateTimeOffset? fimDaFase, int ordemDaFase) = (etapa.Id, fase.Fim, fase.Ordem);

        Result resultado = processo.AplicarDocumentoDaRetificacao(new(new([], [new(etapa.Chave.Valor, 0, etapa.Inicio, NovoFim)]), processo.Declaracao().Exigencias));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        processo.Etapas.First(e => e.Id == id).Fim.Should().Be(NovoFim);
        processo.CronogramaFases.Single().Fim.Should().Be(fimDaFase);
        processo.CronogramaFases.Single().Ordem.Should().Be(ordemDaFase);
    }

    [Fact(DisplayName = "Retificar os períodos de um processo em rascunho é recusado e nada muda")]
    public void RetificarPeriodos_ProcessoEmRascunho_Recusa()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        FaseCronograma fase = processo.CronogramaFases.Single();
        DateTimeOffset? fimAntes = fase.Fim;

        Result resultado = processo.AplicarDocumentoDaRetificacao(new(new([new(fase.Chave.Valor, 0, fase.Inicio, NovoFim)], []), processo.Declaracao().Exigencias));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.TransicaoInvalida");
        processo.CronogramaFases.Single().Fim.Should().Be(fimAntes);
    }

    [Fact(DisplayName = "Chave que nenhuma fase tem é defeito de quem chamou e nada é gravado")]
    public void RetificarPeriodos_ChaveDesconhecida_LancaSemAlterarNada()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        DateTimeOffset? fimAntes = processo.CronogramaFases.Single().Fim;

        Action retificar = () => processo.AplicarDocumentoDaRetificacao(new(new([new("fase-que-nao-existe", 0, null, NovoFim)], []), processo.Declaracao().Exigencias));

        retificar.Should().Throw<InvalidOperationException>();
        processo.CronogramaFases.Single().Fim.Should().Be(fimAntes);
    }

    [Fact(DisplayName = "Só os períodos das partes que o processo já tem seguem para a retificação")]
    public void SomenteDasPartesDe_ParteIncluidaNoDocumento_FicaDeFora()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        string chave = processo.CronogramaFases.Single().Chave.Valor;
        PeriodosRetificados doDocumento = new([new(chave, 0, null, NovoFim), new("fase-nova", 0, null, NovoFim)], []);

        PeriodosRetificados mantidos = doDocumento.SomenteDasPartesDe(processo.Declaracao());

        mantidos.Fases.Select(periodo => periodo.Chave).Should().Equal(chave);
    }

    [Fact(DisplayName = "A origem das posições leva a fase e a etapa do processo à posição em que o documento as trouxe, achadas pela chave")]
    public void OrigemDasPosicoes_PartesTrazidasEmOutraPosicao_ApontamAPosicaoDoDocumento()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        string chaveDaFase = processo.CronogramaFases.Single().Chave.Valor;
        string chaveDaEtapa = processo.Etapas.OrderBy(e => e.Ordem).First().Chave.Valor;
        PeriodosRetificados doDocumento = new([new(chaveDaFase, 3, null, NovoFim)], [new(chaveDaEtapa, 5, null, NovoFim)]);

        OrigemNoDocumento origem = doDocumento.OrigemDasPosicoes(processo.Declaracao());

        origem.PosicaoDeOrigem("fases", 0).Should().Be(3);
        origem.PosicaoDeOrigem("etapas", 0).Should().Be(5);
    }

    [Fact(DisplayName = "A parte que o documento não trouxe fica depois das partes que ele trouxe, e nunca na posição de outra")]
    public void OrigemDasPosicoes_ParteForaDoDocumento_FicaDepoisDasQueODocumentoTrouxe()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);
        PeriodosRetificados doDocumento = new([new("fase_que_o_processo_nao_tem", 0, null, NovoFim)], []);

        OrigemNoDocumento origem = doDocumento.OrigemDasPosicoes(processo.Declaracao());

        origem.PosicaoDeOrigem("fases", 0).Should().Be(1, "a posição 0 do documento é de outra fase");
    }

    [Fact(DisplayName = "Sem nenhuma parte no documento, a parte do processo fica na primeira posição depois delas")]
    public void OrigemDasPosicoes_DocumentoSemPartes_FicaNaPrimeiraPosicao()
    {
        ProcessoSeletivo processo = NovoProcessoPublicado(Relogio(), out _);

        OrigemNoDocumento origem = new PeriodosRetificados([], []).OrigemDasPosicoes(processo.Declaracao());

        origem.PosicaoDeOrigem("fases", 0).Should().Be(0);
    }
}

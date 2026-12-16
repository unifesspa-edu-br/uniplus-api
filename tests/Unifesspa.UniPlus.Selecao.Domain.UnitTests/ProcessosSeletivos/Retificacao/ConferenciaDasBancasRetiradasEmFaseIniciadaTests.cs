namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDasBancasRetiradasEmFaseIniciadaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conferir_RetiradaEmFaseNaoIniciada_NaoRecusa(bool naEtapa)
    {
        FaseCronograma fase = Fase(1, "PROVA");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo);
        Conferir(fase, etapa, false, Retirada(fase, etapa, naEtapa, "primeira")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(false, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    [InlineData(true, 1, RetificacaoErrorCodes.FaseEmAndamentoAlterada)]
    [InlineData(true, -1, RetificacaoErrorCodes.FaseConcluidaAlterada)]
    public void Conferir_DuasRetiradasNaMesmaLista_RecusaCadaBanca(bool naEtapa, int fim, string codigo)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-10), Instante.AddDays(fim)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "entrevista", 1m, fase.Codigo);
        IReadOnlyList<FieldError> recusas = Conferir(fase, etapa, true,
            Retirada(fase, etapa, naEtapa, "primeira"), Retirada(fase, etapa, naEtapa, "segunda"));
        recusas.Should().HaveCount(2);
        recusas.Should().OnlyContain(recusa => recusa.Field == "/bancas" && recusa.Error.Code == codigo);
        recusas[0].Error.Message.Should().Contain("primeira");
        recusas[1].Error.Message.Should().Contain("segunda");
    }

    private static BancaRetirada Retirada(FaseCronograma fase, EtapaProcesso etapa, bool naEtapa, string chave) =>
        new(naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase, naEtapa ? etapa.Chave.Valor : fase.Chave.Valor, ChaveDe(chave), Guid.CreateVersion7(), "/bancas");

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma fase, EtapaProcesso etapa, bool iniciada, params BancaRetirada[] retiradas) =>
        ConferenciaDasBancasEmFaseIniciada.Conferir(new([]), new([fase], [etapa], Dados(iniciada ? Iniciadas(fase) : Iniciadas())), retiradas);
}

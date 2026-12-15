namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class MudancaNosMotivosTests
{
    [Fact]
    public void RetiradosAceitos_AvaliacaoIniciadaEmUmLugar_RetornaSomenteOsDemais()
    {
        Guid fase = Guid.CreateVersion7();
        Guid etapa = Guid.CreateVersion7();
        MotivoComLugar recusado = new(new MotivoNoDocumento(0, "fase", null, "TIPO", "A", null), LugarDaDecisao.DaFase(fase));
        MotivoComLugar aceito = new(new MotivoNoDocumento(1, null, "etapa", "OUTRO_TIPO", "B", null), LugarDaDecisao.DaEtapa(etapa));
        MudancaNosMotivos mudanca = new([], [recusado, aceito], []);
        FasesIniciadas iniciadas = new([KeyValuePair.Create(fase, (Guid?)null)], fasesProdutoras: [fase]);

        mudanca.RetiradosAceitos(iniciadas).Should().Equal(aceito);
    }
}

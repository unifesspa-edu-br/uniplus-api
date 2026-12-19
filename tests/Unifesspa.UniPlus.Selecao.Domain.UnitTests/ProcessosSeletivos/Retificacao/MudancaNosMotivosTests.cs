namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

public sealed class MudancaNosMotivosTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apurar_EtapaRetiradaComOuSemMotivoNoDocumento_SeparaMotivos(bool citaMotivo)
    {
        EtapaProcesso retirada = EtapaComPeso(Guid.CreateVersion7(), "Retirada", 1, "PROVA");
        EtapaProcesso mantida = EtapaComPeso(Guid.CreateVersion7(), "Mantida", 1, "PROVA");
        MotivoNoDocumento doLugar = new(0, null, retirada.Chave.Valor, "TIPO", "SAI", null);
        MotivoNoDocumento conservado = new(1, null, mantida.Chave.Valor, "TIPO", "FICA", null);
        MotivoNoDocumento explicito = new(2, null, mantida.Chave.Valor, "TIPO", "EXPLICITO", null);
        AlteracoesDoDocumento alteracoes = new([new("/etapas", retirada.Chave.Valor, null, "/etapas", TipoDaAlteracao.ParteRetirada)]);

        MudancaNosMotivos resultado = MudancaNosMotivos.Apurar([doLugar, conservado, explicito],
            citaMotivo ? [doLugar, conservado] : [conservado], Declarada([], [mantida]), Publicada([], [retirada, mantida]), alteracoes);

        SemInclusoes(resultado);
        resultado.Retirados.Should().Equal(new MotivoComLugar(explicito, LugarDaDecisao.DaEtapa(mantida.Id)));
        resultado.DoLugarRetirado.Should().Equal(new MotivoComLugar(doLugar, LugarDaDecisao.DaEtapa(retirada.Id)));
        resultado.RetiradosAceitos(FasesIniciadas.Nenhuma).Should().Equal([.. resultado.Retirados, .. resultado.DoLugarRetirado]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apurar_FaseRetirada_EtapaSaiSomenteQuandoRetirada(bool retiraEtapa)
    {
        FaseCronograma fase = Fase(1, "PROVA");
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        MotivoNoDocumento daFase = new(0, fase.Chave.Valor, null, "TIPO", "FASE", null);
        MotivoNoDocumento daEtapa = new(1, null, etapa.Chave.Valor, "TIPO", "ETAPA", null);
        List<AlteracoesDoDocumento.Alteracao> itens = [new("/cronograma/fases", fase.Chave.Valor, null, "/cronograma/fases", TipoDaAlteracao.ParteRetirada)];
        if (retiraEtapa) itens.Add(new("/etapas", etapa.Chave.Valor, null, "/etapas", TipoDaAlteracao.ParteRetirada));

        MudancaNosMotivos resultado = MudancaNosMotivos.Apurar([daFase, daEtapa], [daFase, daEtapa],
            Declarada([], retiraEtapa ? [] : [etapa]), Publicada([fase], [etapa]), new(itens));

        SemInclusoes(resultado);
        resultado.Retirados.Should().BeEmpty();
        MotivoComLugar motivoFase = new(daFase, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId));
        resultado.DoLugarRetirado.Should().Equal(retiraEtapa ? [motivoFase, new(daEtapa, LugarDaDecisao.DaEtapa(etapa.Id))] : [motivoFase]);
    }

    private static void SemInclusoes(MudancaNosMotivos resultado)
    {
        resultado.Incluidos.Should().BeEmpty();
        resultado.SemLugar.Should().BeEmpty();
    }

    private static ConfiguracaoDeclarada Declarada(FaseCronograma[] fases, EtapaProcesso[] etapas)
    {
        ConfiguracaoPublicada publicada = Publicada(fases, etapas);
        return new(null!, publicada.Cronograma, publicada.Avaliacao, publicada.Vagas, publicada.Exigencias, publicada.Coleta, publicada.DivulgacaoETaxa);
    }

    private static ConfiguracaoPublicada Publicada(FaseCronograma[] fases, EtapaProcesso[] etapas) => new(
        new CronogramaDeclarado(null, null, fases), new AvaliacaoDeclarada(etapas, [], null),
        new VagasDeclaradas([], new(1, false), false, null, null, null, null), new ExigenciasDeclaradas([], []),
        new ColetaDeclarada([], [], [], [], [], [], null), new DivulgacaoETaxaDeclaradas(null, null), null);

    [Fact]
    public void RetiradosAceitos_ComLugarRetiradoIniciado_IncluiMotivoDoLugar()
    {
        Guid fase = Guid.CreateVersion7();
        MotivoComLugar doLugar = new(new MotivoNoDocumento(0, "fase", null, "TIPO", "A", null), LugarDaDecisao.DaFase(fase));
        MotivoComLugar explicito = new(new MotivoNoDocumento(1, null, "etapa", "TIPO", "B", null), LugarDaDecisao.DaEtapa(Guid.CreateVersion7()));
        MudancaNosMotivos mudanca = new([], [explicito], []) { DoLugarRetirado = [doLugar] };
        FasesIniciadas iniciadas = new([KeyValuePair.Create(fase, (Guid?)null)], fasesProdutoras: [fase]);

        mudanca.RetiradosAceitos(iniciadas).Should().Equal(explicito, doLugar);
    }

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

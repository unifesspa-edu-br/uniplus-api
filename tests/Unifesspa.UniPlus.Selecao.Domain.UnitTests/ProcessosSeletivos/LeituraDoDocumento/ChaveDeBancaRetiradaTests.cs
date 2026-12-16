namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ChaveDeBancaRetiradaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_ChaveDeBancaRetiradaEmOutroLugar_RecusaNaChave(bool naEtapa)
    {
        ConfiguracaoDeclarada configuracao = ComBancaRetirada();
        BancaNoDocumento banca = Banca(2, "retirada", "ANALISE_RECURSOS", []);
        DeclaracoesDoDocumento original = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        DeclaracoesDoDocumento documento = naEtapa
            ? original with { Fases = [], Etapas = [original.Etapas.Single() with { Chave = configuracao.Avaliacao.Etapas[0].Chave.Valor, PosicaoNoDocumento = 3, Bancas = [banca] }] }
            : Documento(Fase(3, configuracao.Cronograma.CronogramaFases[0].Chave.Valor) with { Bancas = [banca] });
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(documento, Cadastros(), configuracao);
        string ponteiro = naEtapa ? "/etapas/3/bancas/2/chave" : "/cronograma/fases/3/bancasRequeridas/2/chave";
        lidas.Origem.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == ponteiro && parte.Causa.Error.Code == DocumentoDaConfiguracaoErrorCodes.ChaveRepetida);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ler_ChaveRetiradaEmParteNova_RecusaNaChave(bool naEtapa)
    {
        ConfiguracaoDeclarada configuracao = ComBancaRetirada();
        BancaNoDocumento banca = Banca(2, "retirada", "ANALISE_RECURSOS", []);
        DeclaracoesDoDocumento original = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        DeclaracoesDoDocumento documento = naEtapa
            ? original with { Fases = [], Etapas = [original.Etapas.Single() with { Chave = "nova", PosicaoNoDocumento = 3, Bancas = [banca] }] }
            : Documento(Fase(3, "nova") with { Bancas = [banca] });
        BancasIncluidasLidas lidas = BancasIncluidasNaRetificacao.Ler(documento, Cadastros(), configuracao);
        string ponteiro = naEtapa ? "/etapas/3/bancas/2/chave" : "/cronograma/fases/3/bancasRequeridas/2/chave";
        lidas.Origem.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == ponteiro && parte.Causa.Error.Code == DocumentoDaConfiguracaoErrorCodes.ChaveRepetida);
    }

    [Fact]
    public void ComPartesIncluidas_ChaveRetirada_PreservaReserva()
    {
        ConfiguracaoDeclarada configuracao = ComBancaRetirada().ComPartesIncluidas([], []);
        configuracao.Cronograma.ChavesDasBancasRetiradas.Should().ContainSingle(chave => chave.Valor == "retirada");
    }

    private static ConfiguracaoDeclarada ComBancaRetirada()
    {
        ConfiguracaoDeclarada original = ConfiguracaoLidaDeTeste.LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        IdentidadeDaBanca identidade = IdentidadesDasBancasDeTeste.Da(BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental,
            Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("retirada").Value));
        identidade.RetirarNaVersao(2);
        CronogramaDeclarado cronograma = CronogramaDeclarado.DasIdentidades(original.Cronograma.Localidade,
            original.Cronograma.AlgoritmoContagemPrazo, original.Cronograma.CronogramaFases, [identidade]);
        return new(original.Identidade, cronograma, original.Avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }
}

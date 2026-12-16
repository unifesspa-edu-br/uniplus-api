namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

public sealed class ConferenciaDasIdentidadesVigentesTests
{
    [Fact]
    public void DasIdentidades_SemLugar_ReuneVigentesDasFasesEDasEtapas()
    {
        IdentidadeDaBanca fase = Identidade("fase", LugarDaBanca.Fase);
        IdentidadeDaBanca etapa = Identidade("etapa", LugarDaBanca.Etapa);
        IdentidadeDaBanca retirada = Identidade("retirada", LugarDaBanca.Fase);
        retirada.RetirarNaVersao(2);
        ConferenciasDasBancasPorChave conferencias = ConferenciasDasBancasPorChave.DasIdentidades([fase, etapa, retirada]);
        conferencias.Buscar(fase.Chave).Should().NotBeNull();
        conferencias.Buscar(etapa.Chave).Should().NotBeNull();
        conferencias.Buscar(retirada.Chave).Should().BeNull();
        retirada.EstaRetirada().Should().BeTrue();
        fase.EstaRetirada().Should().BeFalse();
    }

    [Fact]
    public void ChavesDasBancasRetiradas_ComFasesEEtapas_ReuneEConservaAsChaves()
    {
        IdentidadeDaBanca fase = Identidade("fase", LugarDaBanca.Fase);
        IdentidadeDaBanca etapa = Identidade("etapa", LugarDaBanca.Etapa);
        fase.RetirarNaVersao(2);
        etapa.RetirarNaVersao(3);
        IdentidadeDaBanca[] identidades = [fase, etapa, Identidade("vigente", LugarDaBanca.Fase)];
        CronogramaDeclarado cronograma = CronogramaDeclarado.DasIdentidades(null, null, [], identidades);
        AvaliacaoDeclarada avaliacao = AvaliacaoDeclarada.DasIdentidades([], [], null, identidades);
        ConfiguracaoDeclarada original = ConfiguracaoLidaDeTeste.LerConfiguracao(
            ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        ConfiguracaoDeclarada declaracao = new(original.Identidade, cronograma, avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        declaracao.ComPartesIncluidas([], []).ChavesDasBancasRetiradas.Should().BeEquivalentTo([fase.Chave, etapa.Chave]);
    }

    private static IdentidadeDaBanca Identidade(string chave, LugarDaBanca lugar) =>
        IdentidadeDaBanca.Criar(Guid.NewGuid(), ChaveLocal.Criar(chave).Value, lugar);
}

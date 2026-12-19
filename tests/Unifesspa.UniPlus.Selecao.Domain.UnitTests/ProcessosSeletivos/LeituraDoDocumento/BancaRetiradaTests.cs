namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class BancaRetiradaTests
{
    [Theory]
    [InlineData(false, "/cronograma/fases")]
    [InlineData(true, "/etapas")]
    public void DosLugaresRetiradosNaRetificacao_LugarComBancas_DevolveTodas(bool naEtapa, string bloco)
    {
        DeclaracoesDoDocumento documento = DocumentoComBancas(naEtapa);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(documento).Configuracao;
        string chave = naEtapa ? documento.Etapas[0].Chave : documento.Fases[0].Chave;
        AlteracoesDoDocumento alteracoes = new([new(bloco, chave, null, bloco, TipoDaAlteracao.ParteRetirada)]);
        IReadOnlyList<BancaRetirada> esperadas = naEtapa
            ? configuracao.Avaliacao.Etapas[0].Bancas.Select(b => new BancaRetirada(LugarDaBanca.Etapa, chave, b.Chave, b.Id, bloco)).ToArray()
            : configuracao.Cronograma.CronogramaFases[0].BancasRequeridas.Select(b => new BancaRetirada(LugarDaBanca.Fase, chave, b.Chave, b.Id, bloco)).ToArray();
        BancaRetirada.DosLugaresRetirados(alteracoes, configuracao).Should().Equal(esperadas);
        esperadas.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(false, "/cronograma/fases", "bancasRequeridas", "/cronograma/fases/0/bancasRequeridas")]
    [InlineData(true, "/etapas", "bancas", "/etapas/0/bancas")]
    public void Das_DuasBancasRetiradasNoMesmoLugar_IdentificaCadaBanca(bool naEtapa, string bloco, string campo, string ponteiro)
    {
        DeclaracoesDoDocumento original = DocumentoComBancas(naEtapa);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(original).Configuracao;
        DeclaracoesDoDocumento enviado = SemDuasBancas(original, naEtapa);
        string chave = naEtapa ? original.Etapas[0].Chave : original.Fases[0].Chave;
        AlteracoesDoDocumento.Alteracao alteracao = new(bloco, chave, campo, ponteiro, TipoDaAlteracao.ParteRetirada);
        IReadOnlyList<BancaRetirada> retiradas = BancaRetirada.Das(enviado, configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, new([alteracao, alteracao]));
        retiradas.Select(banca => banca.Banca.Valor).Should().Equal("primeira", "segunda");
        retiradas.Should().OnlyContain(banca => banca.Lugar == (naEtapa ? LugarDaBanca.Etapa : LugarDaBanca.Fase) && banca.ChaveDoLugar == chave && banca.Ponteiro == ponteiro && banca.Id != Guid.Empty);
        retiradas.Should().OnlyContain(banca => BancaRetirada.Corresponde(alteracao));
        retiradas.Select(banca => banca.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Das_BancasMantidas_NaoIdentificaRetirada()
    {
        DeclaracoesDoDocumento documento = DocumentoComBancas(false);
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(documento).Configuracao;
        BancaRetirada.Das(documento, configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, new([])).Should().BeEmpty();
    }

    [Theory]
    [InlineData("/cronograma/fases", "fase", "bancasRequeridas", TipoDaAlteracao.ParteRetirada, true)]
    [InlineData("/etapas", "etapa", "bancas", TipoDaAlteracao.ParteRetirada, true)]
    [InlineData("/etapas", "etapa", "bancas", TipoDaAlteracao.ParteIncluida, false)]
    [InlineData("/etapas", "etapa", null, TipoDaAlteracao.ParteRetirada, false)]
    [InlineData("/etapas", null, "bancas", TipoDaAlteracao.ParteRetirada, false)]
    [InlineData("/outro", "etapa", "bancas", TipoDaAlteracao.ParteRetirada, false)]
    public void Corresponde_FormaDaAlteracao_ReconheceApenasRetiradaDeBanca(string bloco, string? chave, string? campo, TipoDaAlteracao tipo, bool esperada) =>
        BancaRetirada.Corresponde(new(bloco, chave, campo, "/ponteiro", tipo)).Should().Be(esperada);

    private static DeclaracoesDoDocumento DocumentoComBancas(bool naEtapa)
    {
        DeclaracoesDoDocumento documento = ConfiguracaoLidaDeTeste.DocumentoComMotivos();
        BancaNoDocumento[] bancas = [BancaDaEtapa(0, "primeira"), BancaDaEtapa(1, "segunda"), BancaDaEtapa(2, "mantida")];
        return naEtapa ? documento with { Etapas = [documento.Etapas[0] with { Bancas = bancas }] }
            : documento with { Fases = [documento.Fases[0] with { Bancas = bancas }, documento.Fases[1]] };
    }

    private static DeclaracoesDoDocumento SemDuasBancas(DeclaracoesDoDocumento documento, bool naEtapa) => naEtapa
        ? documento with { Etapas = [documento.Etapas[0] with { Bancas = [documento.Etapas[0].Bancas[2]] }] }
        : documento with { Fases = [documento.Fases[0] with { Bancas = [documento.Fases[0].Bancas[2]] }, documento.Fases[1]] };
}

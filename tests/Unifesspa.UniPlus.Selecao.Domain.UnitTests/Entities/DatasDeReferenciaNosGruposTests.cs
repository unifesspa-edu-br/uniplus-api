namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;

public sealed class DatasDeReferenciaNosGruposTests
{
    [Theory]
    [InlineData("IDADE_MEMBRO_FAMILIA")]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA")]
    public void Conferir_CitacaoSomenteNoSubitem_ExigeEResolveData(string dado)
    {
        ConfiguracaoDeclarada semData = Declaracao(dado, citacaoNoSubitem: true, citacaoFora: false, comData: false);
        ConfiguracaoDeclarada comData = Declaracao(dado, citacaoNoSubitem: true, citacaoFora: false, comData: true);

        DatasDeReferenciaDosDados.Conferir(semData, CadastrosDeTeste.Padrao).Should().ContainSingle()
            .Which.Error.Code.Should().Be("ProcessoSeletivo.ReferenciaTemporalFatosAusente");
        DatasDeReferenciaDosDados.Resolver(comData, CadastrosDeTeste.Padrao, TimeZoneInfo.Utc).Should().ContainSingle()
            .Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado(dado, new DateOnly(2026, 2, 1), null));
    }

    [Theory]
    [InlineData("IDADE_MEMBRO_FAMILIA")]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA")]
    public void Conferir_DadoSemCitacao_NaoExigeData(string dado)
    {
        ConfiguracaoDeclarada declaracao = Declaracao(dado, citacaoNoSubitem: false, citacaoFora: false, comData: false);

        DatasDeReferenciaDosDados.Conferir(declaracao, CadastrosDeTeste.Padrao).Should().BeEmpty();
        DatasDeReferenciaDosDados.Resolver(declaracao, CadastrosDeTeste.Padrao, TimeZoneInfo.Utc).Should().BeEmpty();
    }

    [Theory]
    [InlineData("IDADE_MEMBRO_FAMILIA")]
    [InlineData("MAIOR_IDADE_MEMBRO_FAMILIA")]
    public void Resolver_CitacaoNoSubitemEFora_GuardaUmaEntrada(string dado)
    {
        ConfiguracaoDeclarada declaracao = Declaracao(dado, citacaoNoSubitem: true, citacaoFora: true, comData: true);

        DatasDeReferenciaDosDados.Resolver(declaracao, CadastrosDeTeste.Padrao, TimeZoneInfo.Utc).Should().ContainSingle()
            .Which.Should().Be(new DatasDeReferenciaDosDados.DataDoDado(dado, new DateOnly(2026, 2, 1), null));
    }

    private static ConfiguracaoDeclarada Declaracao(string dado, bool citacaoNoSubitem, bool citacaoFora, bool comData)
    {
        ConfiguracaoDeclarada original = NovoProcessoConforme().Declaracao();
        FatoColetado subitem = Campo("CAMPO_MEMBRO_FAMILIA", citacaoNoSubitem ? dado : null);
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("COMPOSICAO", 0).ComCampos(subitem).Construir();
        FatoColetado[] campos = citacaoFora ? [subitem, Campo("OUTRO_CAMPO", dado)] : [subitem];
        ColetaDeclarada coleta = new(campos, [grupo], original.Coleta.Formularios, [], [], [],
            comData ? ReferenciaTemporalFatos.Criar(ReferenciaTipo.DataEspecifica, new DateOnly(2026, 2, 1), null).Value! : null);
        return new ConfiguracaoDeclarada(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas,
            original.Exigencias, coleta, original.DivulgacaoETaxa);
    }

    private static FatoColetado Campo(string codigo, string? citado) => FatoColetadoDeTeste.Coletando(codigo, 0)
        .ExibidoQuando(citado is null ? null : ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();
}

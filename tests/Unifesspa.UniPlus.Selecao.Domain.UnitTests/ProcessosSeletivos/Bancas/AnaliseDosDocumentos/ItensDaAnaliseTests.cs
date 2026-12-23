namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static AnaliseDeTeste;

public sealed class ItensDaAnaliseTests
{
    private static readonly Guid OutraEtapaId = Guid.Parse("01990000-0000-7000-8000-000000000029");

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, true, true)]
    public void DaEtapa_DocumentoComArquivoOuObrigatorioNaoDispensado_FormaItemQueDizSeFoiApresentado(
        bool obrigatoria, bool dispensada, bool temArquivo, bool apresentado)
    {
        DocumentoExigido documento = Documento(obrigatoria);

        ItensDaAnalise analise = Analise([RegraDe(documento)], Enviada(documento) with { Dispensada = dispensada, TemArquivo = temArquivo });

        ItemDaAnalise item = analise.ADecidir.Should().ContainSingle().Subject;
        item.Apresentado.Should().Be(apresentado);
        item.ItemId.Should().Be(ItemDaAnalise.IdentificadorDe(ParecerDeTeste.AvaliacaoId, documento.Id, null));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void DaEtapa_FacultativaOuDispensadaSemArquivo_NaoFormaItem(bool obrigatoria, bool dispensada)
    {
        DocumentoExigido documento = Documento(obrigatoria);

        Analise([RegraDe(documento)], NaoEnviada(documento) with { Dispensada = dispensada }).ADecidir.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ELIMINA_DO_PROCESSO", 1)]
    [InlineData("SEM_EFEITO_NO_RESULTADO", 0)]
    public void DaEtapa_FacultativaNaoEnviada_FormaItemSoQuandoMudaOResultado(string consequencia, int itens)
    {
        DocumentoExigido documento = Documento(obrigatorio: false, consequencia);

        Analise([RegraDe(documento)], NaoEnviada(documento)).ADecidir.Should().HaveCount(itens);
    }

    [Fact]
    public void DaEtapa_FacultativaDispensadaDeGrupoComConsequencia_NaoFormaItem()
    {
        DocumentoExigido rg = Documento(obrigatorio: false);
        DocumentoExigido cin = Documento(obrigatorio: false);

        Analise([BastaUmComConsequencia("ELIMINA_DO_PROCESSO", RegraDe(rg), RegraDe(cin))], Dispensada(rg), Enviada(cin))
            .ADecidir.Should().ContainSingle().Which.ExigenciaId.Should().Be(cin.Id);
    }

    [Fact]
    public void DaEtapa_GrupoComConsequenciaSemNenhumEnvio_FormaItemDeCadaAlternativa()
    {
        DocumentoExigido rg = Documento(obrigatorio: false);
        DocumentoExigido cin = Documento(obrigatorio: false);

        Analise([BastaUmComConsequencia("ELIMINA_DO_PROCESSO", RegraDe(rg), RegraDe(cin))], NaoEnviada(rg), NaoEnviada(cin))
            .ADecidir.Select(static item => item.ExigenciaId).Should().Equal(rg.Id, cin.Id);
    }

    [Fact]
    public void DaEtapa_GrupoSemConsequenciaSemNenhumEnvio_FormaItemSoDaObrigatoria()
    {
        DocumentoExigido obrigatorio = Documento();
        DocumentoExigido facultativo = Documento(obrigatorio: false);

        Analise([BastaUm(RegraDe(obrigatorio), RegraDe(facultativo))], NaoEnviada(obrigatorio), NaoEnviada(facultativo))
            .ADecidir.Should().ContainSingle().Which.ExigenciaId.Should().Be(obrigatorio.Id);
    }

    // Quem lê o cadastro pode não dar como obrigatória a exigência que ainda não se sabe se vale: a regra diz que ela muda o resultado.
    [Fact]
    public void DaEtapa_ObrigatoriaIndeterminadaNaoEnviada_FormaItem()
    {
        DocumentoExigido documento = DocumentoIndeterminado();

        Analise([RegraDe(documento)], NaoEnviada(documento) with { Obrigatoria = false })
            .ADecidir.Should().ContainSingle().Which.Apresentado.Should().BeFalse();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void DaEtapa_QueAguardaOutraFase_FormaItemSoComArquivo(bool temArquivo, int itens)
    {
        DocumentoExigido documento = DocumentoIndeterminado();
        ExigenciaDoCadastro[] exigencias = [Enviada(documento) with { TemArquivo = temArquivo }];

        ItensDaAnalise.DaEtapa(ParecerDeTeste.EtapaDaBancaId, ParecerDeTeste.AvaliacaoId, exigencias,
            Comprovacao([RegraDe(documento)], exigencias, documento.Id)).ADecidir.Should().HaveCount(itens);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DaEtapa_ExigenciaSemEtapaOuDeOutraEtapa_FicaForaDaBanca(bool deOutraEtapa)
    {
        DocumentoExigido documento = DocumentoDaEtapa(deOutraEtapa ? OutraEtapaId : null);

        Analise([RegraDe(documento)], Enviada(documento)).ADecidir.Should().BeEmpty();
    }

    [Fact]
    public void DaEtapa_MesmaExigenciaDeDuasPessoasDaFamilia_FormaDoisItensNaOrdemDoComprovante()
    {
        DocumentoExigido daFamilia = Documento();
        DocumentoExigido daPessoaCandidata = Documento();

        ItensDaAnalise analise = Analise([RegraDe(daFamilia, Familia), RegraDe(daPessoaCandidata)],
            Enviada(daFamilia, "pessoa-2"), Enviada(daFamilia, "pessoa-1"), Enviada(daPessoaCandidata));

        analise.ADecidir.Select(static item => (item.ExigenciaId, item.OcorrenciaId)).Should().Equal(
            (daFamilia.Id, "pessoa-2"), (daFamilia.Id, "pessoa-1"), (daPessoaCandidata.Id, null));
        analise.ADecidir.Select(static item => item.ItemId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void DaEtapa_ExigenciaForaDasRegras_Falha() =>
        FluentActions.Invoking(static () => Analise([RegraDe(Documento())], Enviada(Documento())))
            .Should().Throw<ArgumentException>().WithParameterName("comprovacao");
}

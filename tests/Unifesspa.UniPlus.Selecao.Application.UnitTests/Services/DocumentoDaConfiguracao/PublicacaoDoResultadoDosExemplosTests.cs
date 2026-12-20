namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PublicacaoDoResultadoDosExemplosTests
{
    [Fact]
    public void JaOcorreu_PreliminarDaProvaDoExemplo_RetornaVerdadeiroSomenteQuandoPublicado()
    {
        EtapaNoDocumento declarada = Ler("inscricao-pelo-sistema.json").Etapas.Single(e => e.Chave == "etapa_prova_objetiva");
        EtapaProcesso etapa = Etapa(declarada);
        ProdutoDaEtapa preliminar = etapa.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Preliminar);
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(Andamento([], [etapa])).Should().BeFalse();
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(Andamento([], [etapa], IdentidadeDoItemDoEdital.DaEtapa(etapa, preliminar))).Should().BeTrue();
    }

    [Fact]
    public void JaOcorreu_ResultadoImportadoDefinitivoPublicado_RetornaFalso()
    {
        FaseNoDocumento declarada = Ler("resultado-importado.json").Fases.Single(f => f.Referencias.TipoFaseCodigo == "RESULTADO_FINAL");
        FaseCronograma fase = Fase(declarada);
        ProdutoDaFase definitivo = fase.Produtos.Single(p => p.Papel == PapelDaPublicacaoPrevista.Definitivo);
        PublicacaoDoResultadoDaClassificacao.JaOcorreu(Andamento([fase], [], IdentidadeDoItemDoEdital.DaFase(fase, definitivo))).Should().BeFalse();
    }

    private static DeclaracoesDoDocumento Ler(string arquivo)
    {
        string caminho = Path.Join(AppContext.BaseDirectory, "Contratos", "selecao-configuracao", "exemplos", arquivo);
        return DeclaracoesDoDocumentoLidas.De(JsonNode.Parse(File.ReadAllText(caminho))!.AsObject());
    }

    private static EtapaProcesso Etapa(EtapaNoDocumento declarada)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), declarada.Identificacao.TipoEtapaCodigo!, "Prova objetiva", true, true, false, false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar(declarada.Chave).Value!,
            new IdentificacaoDaEtapa(declarada.Identificacao.Nome!, declarada.Identificacao.Carater!.Value, tipo, declarada.PosicaoNoDocumento + 1, declarada.Identificacao.FaseChave),
            new DeclaracaoDaAvaliacaoDaEtapa(declarada.Identificacao.Peso, declarada.Identificacao.NotaMinima, declarada.Avaliacao.NotaMaxima, declarada.Avaliacao.PassoDoLancamento, declarada.Avaliacao.Forma, null, null)).Value!;
        etapa.DefinirProdutos([.. declarada.PublicacoesPrevistas.Select(p => ProdutoDaEtapa.Criar(p.AtoCodigo, p.Papel))]).IsSuccess.Should().BeTrue();
        etapa.DefinirTiposDeDecisao(declarada.TiposDeDecisao!).IsSuccess.Should().BeTrue();
        return etapa;
    }

    private static FaseCronograma Fase(FaseNoDocumento declarada) => FaseCronograma.Criar(
        ChaveLocal.Criar(declarada.Chave).Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), declarada.Referencias.TipoFaseCodigo, OrigemDataFase.NoEdital, false, false, false, false),
        new DecisoesDeCronogramaDaFase(declarada.PosicaoNoDocumento + 1, declarada.Janela.Inicio, declarada.Janela.Fim, UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([.. declarada.Publicacoes.Produtos.Select(p => ProdutoDaFase.Criar(p.AtoCodigo, p.Papel))], null, declarada.Publicacoes.TiposDeDecisao), []).Value!;

    private static AndamentoDasFases Andamento(FaseCronograma[] fases, EtapaProcesso[] etapas, params IdentidadeDoItemDoEdital[] itens) =>
        new(fases, etapas, new DadosDaExecucao { Instante = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero), FasesIniciadas = new([]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>(itens) });
}

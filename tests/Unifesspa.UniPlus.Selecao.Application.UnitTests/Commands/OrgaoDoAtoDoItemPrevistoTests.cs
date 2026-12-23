namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>
/// O ato do item previsto sai em nome da unidade que conduz a fase na versão publicada vigente, e o endereço do documento
/// continua o da unidade administradora, que identifica o certame.
/// </summary>
public sealed class OrgaoDoAtoDoItemPrevistoTests
{
    // Uma fase da CGA que não é organizada em chamadas: o resultado dela se publica pelo processo inteiro.
    private const string FaseDaCga = "MATRICULA";

    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private AtoNormativoPublicado? _entregue;
    private AtoDoProcesso? _gravado;

    public OrgaoDoAtoDoItemPrevistoTests()
    {
        _cenario.Registro.RegistrarAsync(Arg.Do<AtoNormativoPublicado>(a => _entregue = a), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(a => _gravado = a), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
    }

    [Fact(DisplayName = "O ato do item da fase leva a sigla da unidade dela, e o endereço do documento continua o da unidade administradora")]
    public async Task ItemDaFase_LevaASiglaDaUnidadeDaFase()
    {
        (ProdutoDaFase daCeps, ProdutoDaFase daCga) = Par();
        _cenario.Cronograma(Fase("INSCRICAO", 1, daCeps), Fase(FaseDaCga, 2, UnidadesDeTeste.Cga, daCga));

        await PublicarAsync(_cenario.Comando(daCga.Id));

        _entregue!.Orgao.Should().Be("CGA");
        _gravado!.IdentificadorNoEnderecoWebDaUnidadeAdministradora.Should().Be("ceps");
    }

    [Fact(DisplayName = "O ato do item da etapa leva a sigla da unidade da fase que contém a etapa")]
    public async Task ItemDaEtapa_LevaASiglaDaUnidadeDaFaseDaEtapa()
    {
        ProdutoDaEtapa item = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        _cenario.EtapasComItens.Add(EtapaDaFaseDaCga(item));
        _cenario.Cronograma(Fase("INSCRICAO", 1), Fase(FaseDaCga, 2, UnidadesDeTeste.Cga));

        await PublicarAsync(_cenario.Comando(item.Id));

        _entregue!.Orgao.Should().Be("CGA");
    }

    [Fact(DisplayName = "A correção do item sai em nome da unidade que conduz a fase na versão vigente")]
    public async Task Correcao_LevaASiglaDaUnidadeVigente()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma(Fase(FaseDaCga, 1, UnidadesDeTeste.Cga, preliminar));
        AtoDoProcesso original = _cenario.Publicado(Materia, preliminar.Id);

        await PublicarAsync(_cenario.Comando(preliminar.Id, corrige: original.Id));

        _entregue!.Orgao.Should().Be("CGA");
        _entregue.Retificacao!.AtoRetificadoId.Should().Be(original.Id);
    }

    private async Task PublicarAsync(PublicarProdutoDoEditalCommand comando)
    {
        (Result<AtoPublicadoDto> resposta, _) = await _cenario.Publicar(comando);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }

    private static EtapaProcesso EtapaDaFaseDaCga(ProdutoDaEtapa item)
    {
        TipoEtapaSnapshot tipo = TipoEtapaSnapshot.Criar(
            Guid.CreateVersion7(), "ANALISE_DOCUMENTAL", "Análise documental",
            admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: false, exigeCorrecaoIndependente: false).Value!;
        EtapaProcesso etapa = EtapaProcesso.Criar(
            ChaveLocal.Criar("etapa_analise_documental").Value!,
            new IdentificacaoDaEtapa("Análise documental", CaraterEtapa.Classificatoria, tipo, Ordem: 9, FaseDaCga),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, 10m, null, FormaDeAvaliacao.Objetiva, null, null)).Value!;
        etapa.DefinirProdutos([item]).IsSuccess.Should().BeTrue();

        return etapa;
    }
}

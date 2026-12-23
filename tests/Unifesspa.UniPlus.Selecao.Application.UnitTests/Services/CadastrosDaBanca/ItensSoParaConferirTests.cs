namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>O que a análise documental mostra dos documentos que ela só confere: o arquivo, sem identificador para decidir, e o dado que os exige.</summary>
public sealed class ItensSoParaConferirTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();
    private readonly EtapaProcesso _preAnalise = EtapasComPreAnaliseDeTeste.PreAnalise(2);
    private readonly EtapaProcesso _biopsicossocial;

    public ItensSoParaConferirTests()
    {
        EtapasComPreAnaliseDeTeste.LigarAPreAnalise(_cenario.Etapa, _preAnalise);
        _biopsicossocial = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.AvaliacaoBiopsicossocial, 3, _preAnalise);
    }

    [Fact(DisplayName = "O documento só para conferir vem com o arquivo, indicado como tal e sem identificador; o da etapa tem identificador")]
    public async Task ItemSoParaConferir_ComArquivoESemIdentificador()
    {
        RegraDeComprovacao daEtapa = Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        RegraDeComprovacao laudo = Exigir(_biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel);
        CadastroALer cadastro = await ConvocarAsync(daEtapa, laudo);
        _cenario.Entregar(_cenario.Inscricao, daEtapa);
        Guid arquivo = _cenario.Entregar(_cenario.Inscricao, laudo).Single().Id;

        ItemDoCadastroDto[] itens = [.. (await _cenario.ListarItensAsync(cadastro)).Itens];

        itens.Select(static item => (item.SoParaConferir, item.ItemId)).Should().Equal(
            (false, ItemDaAnalise.IdentificadorDe(cadastro.AvaliacaoId, daEtapa.DocumentoExigido!.Id, null)), (true, null));
        (itens[1].Situacao.Codigo, itens[1].Arquivos!.Single().ArquivoId).Should().Be(("ENTREGUE", arquivo));
        JsonElement resposta = JsonSerializer.SerializeToElement(itens[1], JsonSerializerOptions.Web);
        resposta.GetProperty("soParaConferir").GetBoolean().Should().BeTrue();
        resposta.TryGetProperty("itemId", out _).Should().BeFalse();
    }

    [Fact(DisplayName = "O documento obrigatório só para conferir que não foi entregue não pede decisão, nem o da exigência sem etapa")]
    public async Task ItemSoParaConferir_NaoEntregue_NaoPedeDecisao()
    {
        CadastroALer cadastro = await ConvocarAsync(
            Exigir(_biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel), Exigir(null, ClassificacaoDeProtecao.Pessoal));

        IReadOnlyList<ItemDoCadastroDto> itens = (await _cenario.ListarItensAsync(cadastro)).Itens;

        itens.Should().HaveCount(2).And.OnlyContain(static item => item.SoParaConferir && item.Obrigatoria && item.ItemId == null);
    }

    [Fact(DisplayName = "O laudo aparece com o tipo de deficiência e a faixa etária que o exigem, lidos com o acesso decidido")]
    public async Task LaudoSoParaConferir_MostraODadoQueOExige()
    {
        RegraDeComprovacao laudo = Exigir(_biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel,
            (CenarioDosDadosAnalisados.Deficiencia, "FISICA"), (CenarioDosDadosAnalisados.FaixaEtaria, 18));
        _cenario.Processo.Responder(CenarioDosDadosAnalisados.Deficiencia, "FISICA").Responder(CenarioDosDadosAnalisados.Nascimento, "2008-06-15");
        CadastroALer cadastro = await ConvocarAsync(laudo);

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(cadastro);

        obtido.Itens.Should().ContainSingle().Which.Indefinida.Should().BeFalse();
        (await _cenario.ListarDeclaradosAsync(cadastro)).SelectMany(static secao => secao.Itens).Select(static item => item.DadoCodigo)
            .Should().Equal(CenarioDosDadosAnalisados.Deficiencia);
        (await _cenario.ListarCalculadosAsync(cadastro)).SelectMany(static daPessoa => daPessoa.Itens).Select(static item => item.DadoCodigo)
            .Should().Equal(CenarioDosDadosAnalisados.FaixaEtaria);
        _cenario.Requisicao.Received().Guardar(Arg.Is<DecisoesDaProjecao>(static decisoes =>
            decisoes.Permite(NaturezaDoItem.Dado, ClassificacaoDeProtecao.Sensivel) && decisoes.Permite(NaturezaDoItem.Arquivo, ClassificacaoDeProtecao.Sensivel)));
    }

    private Task<CadastroALer> ConvocarAsync(params RegraDeComprovacao[] exigencias) =>
        _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa, _preAnalise, _biopsicossocial], exigencias));
}

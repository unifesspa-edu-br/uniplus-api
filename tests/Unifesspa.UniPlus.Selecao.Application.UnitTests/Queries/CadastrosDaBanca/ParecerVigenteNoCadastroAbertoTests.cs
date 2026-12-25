namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ParecerVigenteNoCadastroAbertoTests
{
    internal const string ItemVisivel = "arquivo_legivel";
    internal const string ItemQueNaoApareceMais = "documento_assinado";
    private const string TextoDoDocumento = "O documento está ilegível.";
    private const string TextoDoAceite = "Justificativa de teste.";
    private static readonly DateTimeOffset Instante = new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Emissao = new(2027, 1, 10);
    private static readonly DateOnly Vencimento = new(2027, 12, 31);
    private static readonly PermissaoSelecao[] DeQuemAvalia = [PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar];

    [Fact]
    public async Task Handle_ParecerDaAtribuicaoAtual_TrazOParecerERespondeOsItensQueQuemLeVe()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        ParecerDaBanca parecer = Registrar(cenario, cadastro.Avaliacao);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ItensDeConferencia.Should().ContainSingle().Which.Resposta.Should().Be("ATENDIDO");
        aberto.ParecerVigente.Should().BeEquivalentTo(new { ParecerId = parecer.Id, Numero = 1, Resultado = "DEFERIDA", TextoDoAceite = "Aceito." });
        aberto.ParecerVigente!.Marcacoes.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Chave = ItemVisivel, Texto = $"Conferir {ItemVisivel}" });
        aberto.ParecerVigente.RegistradoPor.Should().BeNull();
    }

    [Fact]
    public async Task Handle_OutroParecerRegistradoDepoisDaLeitura_TrazOQueOCadastroLidoIndica()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        ParecerDaBanca indicado = Registrar(cenario, cadastro.Avaliacao);
        ParecerDaBanca seguinte = Registrar(cenario, Receber(cenario).Avaliacao);
        cenario.Avaliacoes.ObterUltimoParecerAsync(cadastro.Avaliacao.Id, Arg.Any<CancellationToken>()).Returns(seguinte);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente!.ParecerId.Should().Be(indicado.Id);
    }

    [Fact]
    public async Task Handle_CadastroDevolvidoDuasVezes_NaoTemParecerVigente()
    {
        CenarioDaConsultaDosCadastros cenario = new([.. DeQuemAvalia, PermissaoSelecao.AvaliacoesConduzir]);
        CadastroRecebido cadastro = Receber(cenario);
        ParecerDaBanca parecer = Registrar(cenario, cadastro.Avaliacao);
        cadastro.Avaliacao.Devolver(Guid.CreateVersion7(), CenarioDaConsultaDosCadastros.Pessoa, TextoSensivelCifrado.Reidratar([1]), Instante);
        ParecerDaBanca segundo = Registrar(cenario, cadastro.Avaliacao, parecer);
        cadastro.Avaliacao.Devolver(Guid.CreateVersion7(), CenarioDaConsultaDosCadastros.Pessoa, TextoSensivelCifrado.Reidratar([1]), Instante);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        segundo.Numero.Should().Be(2);
        aberto.ParecerVigente.Should().BeNull();
    }

    [Fact]
    public async Task Handle_DocumentoQueQuemLePodeAbrir_TrazOMotivoOsTextosOsItensDoEditalEAsDatas()
    {
        (CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro, Guid itemId) = ComDocumentoNaoAceito(publicoConhecido: true);

        ParecerVigenteDto parecer = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ParecerVigente!;

        ItemDoParecerVigenteDto item = parecer.Itens.Should().ContainSingle().Subject;
        (item.ItemId, item.Resultado, item.Texto).Should().Be((itemId, "NAO_ACEITO", TextoDoDocumento));
        item.MotivoId.Should().NotBeNull();
        item.ItensDoEdital.Should().Equal("9.14");
        (item.DataDeEmissao, item.DataDeVencimento).Should().Be((Emissao, Vencimento));
        parecer.TextoDoAceite.Should().Be(TextoDoAceite);
    }

    [Fact]
    public async Task Handle_DocumentoQueQuemLeNaoPodeAbrir_TrazSoOResultado()
    {
        (CenarioDaConsultaDosCadastros cenario, CadastroRecebido cadastro, Guid itemId) = ComDocumentoNaoAceito(publicoConhecido: false);

        CadastroAbertoDto aberto = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!;

        aberto.ParecerVigente!.Itens.Should().Equal(new ItemDoParecerVigenteDto(itemId, "NAO_ACEITO", null, null, null));
        aberto.ParecerVigente.TextoDoAceite.Should().BeNull();
        JsonSerializer.Serialize(aberto.ParecerVigente, JsonSerializerOptions.Web).Should()
            .NotContain(TextoDoDocumento).And.NotContain(TextoDoAceite).And.NotContain("9.14")
            .And.NotContain("motivoId").And.NotContain("itensDoEdital").And.NotContain("textoDoAceite")
            .And.NotContain("dataDeEmissao").And.NotContain("dataDeVencimento");
    }

    [Fact]
    public async Task Handle_DocumentoQueALeituraNaoTrazMais_TrazSoOResultado()
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        CadastroRecebido cadastro = Receber(cenario);
        Guid itemId = Guid.CreateVersion7();
        Decifrar(cenario, Registrar(cenario, cadastro.Avaliacao), itemId);

        ParecerVigenteDto parecer = (await cenario.AbrirAsync(cadastro.Avaliacao.Id)).Value!.ParecerVigente!;

        parecer.Itens.Should().Equal(new ItemDoParecerVigenteDto(itemId, "NAO_ACEITO", null, null, null));
        parecer.TextoDoAceite.Should().BeNull();
    }

    // O público da etapa depende da renda declarada na habilitação: sem o envio dela, não se sabe se a pessoa passa pela etapa, e o
    // documento não se abre.
    private static (CenarioDaConsultaDosCadastros Cenario, CadastroRecebido Cadastro, Guid ItemId) ComDocumentoNaoAceito(bool publicoConhecido)
    {
        CenarioDaConsultaDosCadastros cenario = new(DeQuemAvalia);
        cenario.Etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        cenario.Exigencias.Add(ExigenciaDaEtapaDeTeste.Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal));
        CadastroRecebido cadastro = Receber(cenario);
        if (publicoConhecido)
        {
            cenario.EnviarHabilitacao(cadastro.Encaminhamento.ConvocacaoId, "BAIXA");
        }

        Guid itemId = ItemDaAnalise.IdentificadorDe(cadastro.Avaliacao.Id, cenario.Exigencias[0].DocumentoExigido!.Id, null);
        Decifrar(cenario, Registrar(cenario, cadastro.Avaliacao), itemId);
        return (cenario, cadastro, itemId);
    }

    private static void Decifrar(CenarioDaConsultaDosCadastros cenario, ParecerDaBanca parecer, Guid itemId)
    {
        DocumentoDecidido documento = new(itemId, Guid.CreateVersion7(), new(Guid.CreateVersion7(), ResultadoDoItemDoParecer.NaoAceito,
            Guid.CreateVersion7(), ["9.14"], TextoDoDocumento, new(0, null))
        { DataDeEmissao = Emissao, DataDeVencimento = Vencimento });
        cenario.Cifrador.DecifrarAsync(parecer, Arg.Any<CancellationToken>()).Returns(new ParecerEmClaro(
            new(parecer.Id, false, null, TextoDoAceite), [documento], new(parecer.Id, null, [])));
    }

    internal static CadastroRecebido Receber(CenarioDaConsultaDosCadastros cenario) => cenario.Receber(
        cenario.Publicar(CenarioDaConsultaDosCadastros.Item(ItemVisivel, 1)), cenario.Designacao);

    internal static ParecerDaBanca Registrar(CenarioDaConsultaDosCadastros cenario, AvaliacaoDaConvocacao avaliacao,
        ParecerDaBanca? anterior = null, string resposta = "ATENDIDO")
    {
        ParecerConferido conferido = Conferir(avaliacao.Id, resposta);
        ParecerCifrado cifrado = new(Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([1]),
            [.. conferido.Itens.Select(static decisao => new ItemCifradoDoParecer(
                Guid.CreateVersion7(), decisao.Item.ItemId, Guid.CreateVersion7(), ConteudoCifradoDoParecer.Reidratar([2])))],
            ConteudoCifradoDasMarcacoes.Reidratar([3]));
        ParecerDaBanca parecer = avaliacao.Concluir(cenario.Designacao!, conferido, cifrado,
            [.. cifrado.Itens.Select(static item => item.ComprovanteId)], anterior, Instante).Value!;
        cenario.Avaliacoes.ObterUltimoParecerAsync(avaliacao.Id, Arg.Any<CancellationToken>()).Returns(parecer);
        cenario.Avaliacoes.ObterParecerAsync(parecer.Id, Arg.Any<CancellationToken>()).Returns(parecer);
        cenario.Cifrador.DecifrarAsync(parecer, Arg.Any<CancellationToken>()).Returns(new ParecerEmClaro(
            new(parecer.Id, conferido.Deferida, conferido.MotivoFavoravelId, conferido.TextoDoAceite), [], new(parecer.Id, null, conferido.Marcacoes)));
        cenario.Cifrador.DecifrarMarcacoesAsync(parecer.Id, parecer.Marcacoes, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDasMarcacoes(parecer.Id, EscolhaDaListaId: null, conferido.Marcacoes));
        return parecer;
    }

    private static ParecerConferido Conferir(Guid avaliacaoId, string resposta)
    {
        Guid motivo = Guid.CreateVersion7();
        ItensDaAnalise analise = ItensDaAnaliseDeTeste.ComUmDocumento(Guid.CreateVersion7(), avaliacaoId);
        string[] chaves = [ItemVisivel, ItemQueNaoApareceMais];
        ParecerInformado informado = new(motivo, "Aceito.",
            [.. analise.ADecidir.Select(item => new DecisaoInformada(item.ItemId, "ACEITO", null, null, null, null, null))],
            [.. chaves.Select(chave => new MarcacaoInformada(chave, resposta))]);
        return ParecerConferido.Conferir(informado, analise, [], [new(motivo, SentidoDoMotivo.Favoravel)], chaves).Value!;
    }
}

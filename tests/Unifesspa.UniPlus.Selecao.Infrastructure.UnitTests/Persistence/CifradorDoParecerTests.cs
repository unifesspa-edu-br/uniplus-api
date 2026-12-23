namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

public sealed class CifradorDoParecerTests
{
    private const int BytesDaCifraEmProducao = 28;
    private static readonly byte[] PrefixoEmProducao = "vault:v1:"u8.ToArray();
    private static readonly Guid Id = Guid.Parse("01990000-0000-7000-8000-000000000001");
    private static readonly Guid OutroId = Guid.Parse("01990000-0000-7000-8000-000000000002");
    private static readonly Guid MotivoId = Guid.Parse("01990000-0000-7000-8000-000000000003");
    private static readonly Guid EscolhaId = Guid.Parse("01990000-0000-7000-8000-000000000004");

    private static readonly ConteudoDoItemDoParecer NaoAceito = new(Id, ResultadoDoItemDoParecer.NaoAceito, MotivoId, ["9.14", "10.2, \"b\""],
        "A declaração não está assinada.\nFalta a página 2.", ArquivosAnalisados.De([new string('a', 64), new string('b', 64)]))
    {
        DataDeEmissao = new(2026, 11, 3),
        DataDeVencimento = new(2036, 11, 3),
    };

    // Quebra de linha, repetição sem diferenciar maiúscula, item vazio e item longo demais.
    private static readonly string[] ItensForaDaRegra = ["9.1\n9.2", "3.8 a)", "3.8 A)", "", "123456789012345678901"];

    private readonly IUniPlusEncryptionService _cifra = Substitute.For<IUniPlusEncryptionService>();
    private readonly IUniPlusBlindIndexService _resumidor = Substitute.For<IUniPlusBlindIndexService>();
    private readonly CifradorDoParecer _cifrador;
    private byte[] _emClaro = [];

    /// <summary>A cifra de teste guarda o que recebeu em claro e devolve um conteúdo do mesmo tamanho que o da cifra em produção.</summary>
    public CifradorDoParecerTests()
    {
        _cifra.EncryptAsync(default!, default!, default).ReturnsForAnyArgs(chamada =>
        {
            _emClaro = chamada.Arg<byte[]>();
            return [.. PrefixoEmProducao, .. Encoding.UTF8.GetBytes(Convert.ToBase64String([.. new byte[BytesDaCifraEmProducao], .. _emClaro]))];
        });
        _cifra.DecryptAsync(default!, default!, default).ReturnsForAnyArgs(chamada =>
            Convert.FromBase64String(Encoding.UTF8.GetString(chamada.Arg<byte[]>()[PrefixoEmProducao.Length..]))[BytesDaCifraEmProducao..]);
        _cifrador = new(_cifra, _resumidor);
        _resumidor.ComputarAsync(default!, default, default).ReturnsForAnyArgs(chamada => chamada.Arg<ReadOnlyMemory<byte>>().ToArray());
    }

    [Fact]
    public async Task Resumir_DistingueOItemEOConteudoAusenteDoVazio()
    {
        byte[] ausente = await _cifrador.ResumirAsync(Id, null, CancellationToken.None);
        byte[] vazio = await _cifrador.ResumirAsync(Id, string.Empty, CancellationToken.None);
        byte[] deOutroItem = await _cifrador.ResumirAsync(MotivoId, null, CancellationToken.None);

        ausente.Should().NotEqual(vazio).And.NotEqual(deOutroItem);
    }

    [Theory]
    [InlineData(true, "Os documentos atendem ao edital.")]
    [InlineData(false, null)]
    public async Task Parecer_CifradoEDecifrado_VoltaIgual(bool deferida, string? texto)
    {
        ConteudoDoParecer original = new(Id, deferida, deferida ? MotivoId : null, texto);

        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        (await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None)).Should().Be(original);
    }

    [Fact]
    public async Task ParecerDeVotacao_ComItensDoEdital_VoltaComEles()
    {
        ConteudoDoParecer original = new(Id, Deferida: false, MotivoId, "Fundamentação fictícia.") { ItensDoEdital = ["9.14", "10.2"] };

        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        (await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None)).Should().BeEquivalentTo(original);
    }

    // O JSON é o gravado antes de o cabeçalho ter os itens do edital, escrito por extenso para que mudar um nome reprove o teste.
    [Fact]
    public async Task Parecer_GravadoSemOsItensDoEdital_ContinuaLido()
    {
        byte[] cabecalho = Encoding.UTF8.GetBytes($$"""{"id":"{{Id}}","deferida":true,"motivoId":"{{MotivoId}}"}""");
        byte[] emClaro = new ConteudoCompletadoEmBlocos(cabecalho, "Texto fictício."u8.ToArray()).ParaBytes(1_024);
        ConteudoCifradoDoParecer gravado = ConteudoCifradoDoParecer.Reidratar(
            await _cifra.EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, emClaro, CancellationToken.None));

        ConteudoDoParecer lido = await _cifrador.DecifrarParecerAsync(Id, gravado, CancellationToken.None);

        lido.Should().Be(new ConteudoDoParecer(Id, true, MotivoId, "Texto fictício."));
        lido.ItensDoEdital.Should().BeEmpty();
    }

    [Fact]
    public async Task ParecerInteiro_DecifradoSemItensDoEdital_DizOMesmoQueOParecerNovo()
    {
        ConteudoDoParecer novo = new(Id, Deferida: true, MotivoId, "Texto.");
        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(novo, CancellationToken.None);

        ConteudoDoParecer lido = await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None);

        lido.DizOMesmoQue(novo with { ParecerId = OutroId, ItensDoEdital = new List<string>() }).Should().BeTrue();
        lido.DizOMesmoQue(novo with { ItensDoEdital = ["9.14"] }).Should().BeFalse();
    }

    [Fact]
    public async Task ParecerDeVotacao_ComOMaiorTextoEMilItensDoEdital_VoltaInteiroENaOrdem()
    {
        ConteudoDoParecer original = new(Id, Deferida: false, MotivoId, new string('€', TextoDoParecer.ComprimentoMaximo))
        {
            ItensDoEdital = MilItensDoEdital(),
        };

        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        ConteudoDoParecer lido = await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None);
        cifrado.ParaBytes().Length.Should().BeGreaterThan(16_384);
        lido.ItensDoEdital.Should().Equal(original.ItensDoEdital);
        lido.Should().BeEquivalentTo(original);
    }

    // A conferência dos itens é de quem registra: o conteúdo já gravado é lido como está.
    [Fact]
    public async Task Parecer_GravadoComItensForaDaRegra_ContinuaLidoComoFoiGravado()
    {
        ConteudoDoParecer gravado = new(Id, Deferida: true, MotivoId, "Texto fictício.") { ItensDoEdital = ItensForaDaRegra };
        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(gravado, CancellationToken.None);

        ConteudoDoParecer lido = await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None);

        lido.ItensDoEdital.Should().Equal(ItensForaDaRegra);
    }

    [Fact]
    public async Task Item_GravadoComItensForaDaRegra_ContinuaLidoComoFoiGravado()
    {
        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(
            NaoAceito with { ItensDoEdital = ItensForaDaRegra }, CancellationToken.None);

        ConteudoDoItemDoParecer lido = await _cifrador.DecifrarItemAsync(Id, cifrado, CancellationToken.None);

        lido.ItensDoEdital.Should().Equal(ItensForaDaRegra);
    }

    /// <summary>Mil itens diferentes, cada um com o maior comprimento aceito e caracteres de três bytes.</summary>
    private static string[] MilItensDoEdital() =>
        [.. Enumerable.Range(1_000, 1_000).Select(static numero => numero + new string('€', ItensDoEditalDescumpridos.TamanhoMaximoDoItem - 4))];

    private static ParecerEmClaro Inteiro(int documentos) => new(
        new(Id, false, null, null),
        [.. Enumerable.Range(0, documentos).Select(static _ =>
            new DocumentoDecidido(Guid.CreateVersion7(), Guid.CreateVersion7(), NaoAceito with { ItemDoParecerId = Guid.CreateVersion7() }))],
        new(Id, null, []));

    [Fact]
    public async Task ParecerInteiro_Cifrado_LevaUmRegistroPorDocumentoComOsIdentificadoresDele()
    {
        ParecerEmClaro parecer = Inteiro(documentos: 40);

        ParecerCifrado cifrado = await _cifrador.CifrarAsync(parecer, CancellationToken.None);

        cifrado.Id.Should().Be(Id);
        cifrado.Itens.Select(static item => (item.Id, item.ItemId, item.ComprovanteId)).Should().Equal(
            parecer.Documentos.Select(static documento => (documento.Conteudo.ItemDoParecerId, documento.ItemId, documento.ComprovanteId)));
    }

    [Fact]
    public async Task ParecerInteiro_ComUmaCifraQueFalha_NaoDevolveConteudoAlgum()
    {
        ParecerEmClaro parecer = Inteiro(documentos: 40);
        int chamadas = 0;
        _cifra.WhenForAnyArgs(cifra => cifra.EncryptAsync(default!, default!, default)).Do(_ =>
        {
            if (Interlocked.Increment(ref chamadas) == 20)
            {
                throw new InvalidOperationException("serviço de chaves fora");
            }
        });

        Func<Task> cifrar = () => _cifrador.CifrarAsync(parecer, CancellationToken.None);

        await cifrar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Item_NaoAceito_VoltaIgual() => await ConferirItemAsync(NaoAceito);

    [Fact]
    public async Task Item_AceitoSemArquivo_VoltaIgual() =>
        await ConferirItemAsync(new(Id, ResultadoDoItemDoParecer.Aceito, MotivoId: null, [], Texto: null, ArquivosAnalisados.De([]))
        {
            DataDeEmissao = null,
            DataDeVencimento = null,
        });

    [Fact]
    public async Task Item_ComUmaSoData_VoltaComElaNoLugarDela()
    {
        await ConferirItemAsync(NaoAceito with { DataDeVencimento = null });
        await ConferirItemAsync(NaoAceito with { DataDeEmissao = null });
    }

    // O texto cresce de byte em byte até passar para o segundo bloco: em nenhum comprimento a data muda o tamanho.
    [Fact]
    public async Task Item_ComESemDatas_OcupaOMesmoTamanhoComQualquerTexto()
    {
        List<int> comDatas = [];
        List<int> semDatas = [];
        for (int caracteres = 1; caracteres <= 1_024; caracteres++)
        {
            ConteudoDoItemDoParecer item = NaoAceito with { Texto = new('a', caracteres) };
            comDatas.Add((await _cifrador.CifrarAsync(item, CancellationToken.None)).ParaBytes().Length);
            semDatas.Add((await _cifrador.CifrarAsync(
                item with { DataDeEmissao = null, DataDeVencimento = null }, CancellationToken.None)).ParaBytes().Length);
        }

        semDatas.Should().Equal(comDatas);
        comDatas.Distinct().Should().HaveCount(2);
    }

    [Theory]
    [InlineData("2026-02-30")]
    [InlineData("")]
    public void DataGravada_QueNaoExiste_FalhaSemMostrarAData(string gravada) =>
        FluentActions.Invoking(() => DataGravada.Ler(gravada))
            .Should().Throw<InvalidOperationException>().WithMessage("O conteúdo cifrado tem uma data que não existe.");

    [Fact]
    public async Task Marcacoes_CifradasEDecifradas_VoltamNaMesmaOrdem()
    {
        ConteudoDasMarcacoes original = new(Id, EscolhaId,
        [
            new("documento_assinado", RespostaDaConferencia.NaoSeAplica),
            new("arquivo_legivel", RespostaDaConferencia.Atendido),
            new("frente_e_verso", RespostaDaConferencia.NaoAtendido),
        ]);

        await ConferirMarcacoesAsync(original);
    }

    [Fact]
    public async Task Marcacoes_ListaSemItem_VoltaVazia() => await ConferirMarcacoesAsync(new(Id, null, []));

    // O JSON é o gravado antes de o cabeçalho dizer qual escolha de lista foi lida.
    [Fact(DisplayName = "A marcação gravada sem dizer qual lista foi lida continua lida, sem escolha")]
    public async Task Marcacoes_GravadasSemAEscolhaDaLista_ContinuamLidas()
    {
        byte[] cabecalho = Encoding.UTF8.GetBytes($$"""{"id":"{{Id}}","marcacoes":[{"chave":"documento_assinado","resposta":1}]}""");
        ConteudoCifradoDasMarcacoes gravado = ConteudoCifradoDasMarcacoes.Reidratar(await _cifra.EncryptAsync(
            SelecaoEncryptionKeys.SensiveisAesGcm, new ConteudoCompletadoEmBlocos(cabecalho, []).ParaBytes(1_024), CancellationToken.None));

        ConteudoDasMarcacoes lido = await _cifrador.DecifrarMarcacoesAsync(Id, gravado, CancellationToken.None);

        (lido.EscolhaDaListaId, lido.Marcacoes.Single().Chave).Should().Be((null, "documento_assinado"));
    }

    // A segunda quantidade é a maior que o parecer aceita: a da lista publicada antes do limite de itens, que continua sendo lida.
    [Theory]
    [InlineData(ItensDeConferenciaDaBanca.MaximoDeItens)]
    [InlineData(ConteudoCifradoDasMarcacoes.MaximoDeRespostas)]
    public async Task Marcacoes_ListaGrandeComAsMaioresChaves_CabeNaColuna(int quantidade) =>
        await ConferirMarcacoesAsync(new(Id, EscolhaId, ListaComAsMaioresChaves(quantidade, RespostaDaConferencia.NaoSeAplica)));

    [Fact]
    public async Task Rascunho_CifradoEDecifrado_VoltaComOInstanteEOEnvioDeCadaMarcacao()
    {
        DateTimeOffset marcadaEm = new(2027, 1, 20, 9, 15, 30, TimeSpan.Zero);
        Guid[] envio = [Guid.CreateVersion7()];
        ConteudoDoRascunho original = new(Id, EscolhaId,
        [
            new("arquivo_legivel", RespostaDaConferencia.Atendido, marcadaEm, envio),
            new("documento_assinado", RespostaDaConferencia.NaoAtendido, marcadaEm.AddMinutes(1), [Guid.CreateVersion7(), envio[0]]),
            new("foto_recente", RespostaDaConferencia.NaoSeAplica, marcadaEm.AddMinutes(2), envio),
        ]);

        ConteudoCifradoDaConferencia cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        (await _cifrador.DecifrarRascunhoAsync(Id, cifrado, CancellationToken.None))
            .Should().BeEquivalentTo(original, static opcoes => opcoes.WithStrictOrdering());
    }

    [Fact]
    public async Task Rascunho_ComPedidosEParecerPreliminar_VoltaComEles()
    {
        ConteudoDoRascunho original = new(Id, EscolhaDaListaId: null, [])
        {
            Pedidos =
            [
                new(new(Guid.CreateVersion7(), null, "2"), "documentos", MotivoId, "A foto está ilegível."),
                new(new(null, "NOME_DA_MAE", null), "cadastro", MotivoId, null),
            ],
            ParecerPreliminar = new(MotivoId, "Conferir a certidão na análise."),
        };

        ConteudoDoRascunho lido = await IrEVoltarAsync(original);

        lido.Pedidos.Should().BeEquivalentTo(original.Pedidos, static opcoes => opcoes.WithStrictOrdering());
        lido.ParecerPreliminar.Should().Be(original.ParecerPreliminar);
    }

    // Cada caractere fora do plano básico é escrito com seis bytes, o maior que um texto aceito ocupa.
    [Fact]
    public async Task Rascunho_ComOMaximoDePedidos_CabeNaColuna()
    {
        ConteudoDoRascunho maior = ComOMaximoDePedidos();

        ConteudoCifradoDaConferencia cifrado = await _cifrador.CifrarAsync(maior, CancellationToken.None);

        cifrado.ParaBytes().Length.Should().BeLessThanOrEqualTo(ConteudoCifradoDaConferencia.TamanhoMaximoEmBytes);
    }

    private async Task<ConteudoDoRascunho> IrEVoltarAsync(ConteudoDoRascunho original) => await _cifrador.DecifrarRascunhoAsync(
        Id, await _cifrador.CifrarAsync(original, CancellationToken.None), CancellationToken.None);

    private static ConteudoDoRascunho ComOMaximoDePedidos()
    {
        string explicacao = string.Concat(Enumerable.Repeat("\U0001F4C4", TextoDoParecer.ComprimentoMaximoDaExplicacaoDoPedido / 2));
        return new(Id, EscolhaId,
        [
            .. ListaComAsMaioresChaves(ConteudoCifradoDasMarcacoes.MaximoDeRespostas, RespostaDaConferencia.NaoSeAplica).Select(static marcacao =>
                new MarcacaoDoRascunho(marcacao.Chave, marcacao.Resposta, new(2027, 1, 20, 9, 0, 0, TimeSpan.Zero), [Guid.CreateVersion7()])),
        ])
        {
            Pedidos = [.. Enumerable.Range(0, ConferenciaDosPedidos.MaximoDePedidos).Select(posicao => new PedidoDoRascunho(
                new(null, new string('D', 100), new string('9', 36)), new string('f', 100), MotivoId, explicacao))],
            ParecerPreliminar = new(MotivoId, string.Concat(Enumerable.Repeat("\U0001F4C4", TextoDoParecer.ComprimentoMaximo / 2))),
        };
    }

    // O máximo de marcações que a gravação aceita, com as maiores chaves, ao longo de cem envios: muito acima do que a pessoa envia.
    [Fact]
    public async Task Rascunho_ComOMaximoDeMarcacoes_CabeNaColuna()
    {
        Guid[][] envios = [.. Enumerable.Range(0, 100).Select(static _ => Enumerable.Range(0, 6).Select(static _ => Guid.CreateVersion7()).ToArray())];
        ConteudoDoRascunho maior = new(Id, EscolhaId,
        [
            .. ListaComAsMaioresChaves(ConteudoCifradoDasMarcacoes.MaximoDeRespostas, RespostaDaConferencia.NaoSeAplica).Select((marcacao, posicao) =>
                new MarcacaoDoRascunho(marcacao.Chave, marcacao.Resposta, new(2027, 1, 20, 9, 0, 0, TimeSpan.Zero), envios[posicao % envios.Length])),
        ]);

        ConteudoCifradoDaConferencia cifrado = await _cifrador.CifrarAsync(maior, CancellationToken.None);

        cifrado.ParaBytes().Length.Should().BeLessThanOrEqualTo(ConteudoCifradoDaConferencia.TamanhoMaximoEmBytes);
    }

    [Fact]
    public async Task Marcacoes_RespostasDiferentes_OcupamOMesmoTamanho()
    {
        List<int> tamanhos = [];
        foreach (RespostaDaConferencia resposta in Enum.GetValues<RespostaDaConferencia>())
        {
            ConteudoCifradoDasMarcacoes cifrado = await _cifrador.CifrarAsync(
                new ConteudoDasMarcacoes(Id, EscolhaId, ListaComAsMaioresChaves(ItensDeConferenciaDaBanca.MaximoDeItens, resposta)),
                CancellationToken.None);
            tamanhos.Add(cifrado.ParaBytes().Length);
        }

        tamanhos.Should().HaveCount(3).And.OnlyContain(tamanho => tamanho == tamanhos[0]);
    }

    [Fact]
    public async Task Marcacoes_UmItemComAMaiorChave_OcupaUmBlocoSo()
    {
        await _cifrador.CifrarAsync(
            new ConteudoDasMarcacoes(Id, EscolhaId, ListaComAsMaioresChaves(1, RespostaDaConferencia.NaoAtendido)), CancellationToken.None);

        _emClaro.Should().HaveCount(1_024);
    }

    [Fact]
    public async Task Marcacoes_RespostaGravadaQueNaoExiste_Falha()
    {
        ConteudoCifradoDasMarcacoes cifrado = await _cifrador.CifrarAsync(
            new ConteudoDasMarcacoes(Id, null, [new("documento_assinado", (RespostaDaConferencia)9)]), CancellationToken.None);

        await FluentActions.Awaiting(() => _cifrador.DecifrarMarcacoesAsync(Id, cifrado, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*resposta de conferência que não existe*");
    }

    [Fact]
    public async Task Devolucao_ComAMaiorJustificativa_CabeNaColunaEVoltaIgual()
    {
        string justificativa = new('€', TextoSensivel.TamanhoMaximoEmCaracteres);

        TextoSensivelCifrado cifrada = await _cifrador.CifrarAsync(new ConteudoDaDevolucao(Id, TextoSensivel.Criar(justificativa)), CancellationToken.None);

        ConteudoDaDevolucao lido = await _cifrador.DecifrarDevolucaoAsync(Id, cifrada, CancellationToken.None);
        lido.DevolucaoId.Should().Be(Id);
        lido.Justificativa.ParaTexto().Should().Be(justificativa);
    }

    [Fact]
    public async Task Item_ComOMaiorTextoEMilItensDoEdital_VoltaInteiroENaOrdem()
    {
        ConteudoDoItemDoParecer original = NaoAceito with
        {
            Texto = new('€', TextoDoParecer.ComprimentoMaximo),
            ItensDoEdital = MilItensDoEdital(),
            Arquivos = new(int.MaxValue, new string('a', 64)),
        };

        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        ConteudoDoItemDoParecer lido = await _cifrador.DecifrarItemAsync(Id, cifrado, CancellationToken.None);
        cifrado.ParaBytes().Length.Should().BeGreaterThan(16_384);
        lido.ItensDoEdital.Should().Equal(original.ItensDoEdital);
        lido.Should().BeEquivalentTo(original);
    }

    [Fact]
    public async Task Parecer_ComOMaiorTexto_CabeNaColuna()
    {
        ConteudoDoParecer original = new(Id, Deferida: true, MotivoId, new string('€', TextoDoParecer.ComprimentoMaximo));

        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        (await _cifrador.DecifrarParecerAsync(Id, cifrado, CancellationToken.None)).Should().Be(original);
    }

    [Theory]
    [InlineData(1, 1_024)]
    [InlineData(300, 1_024)]
    [InlineData(1_024, 2_048)]
    public async Task Item_TextoDeCadaTamanho_OcupaBlocosInteirosDeMilEVinteEQuatroBytes(int caracteres, int esperado)
    {
        await _cifrador.CifrarAsync(NaoAceito with { Texto = new('a', caracteres) }, CancellationToken.None);

        _emClaro.Should().HaveCount(esperado);
    }

    [Fact]
    public async Task Item_AceitoENaoAceitoComTextoCurto_TemOMesmoTamanho()
    {
        ConteudoCifradoDoParecer naoAceito = await _cifrador.CifrarAsync(NaoAceito, CancellationToken.None);
        ConteudoCifradoDoParecer aceito = await _cifrador.CifrarAsync(
            new ConteudoDoItemDoParecer(Id, ResultadoDoItemDoParecer.Aceito, null, [], null, NaoAceito.Arquivos) { DataDeEmissao = null, DataDeVencimento = null },
            CancellationToken.None);

        aceito.ParaBytes().Should().HaveSameCount(naoAceito.ParaBytes());
    }

    [Fact]
    public async Task Decifrar_ConteudoDeOutroRegistro_Falha()
    {
        ConteudoCifradoDoParecer parecer = await _cifrador.CifrarAsync(new ConteudoDoParecer(Id, false, null, null), CancellationToken.None);
        ConteudoCifradoDoParecer item = await _cifrador.CifrarAsync(NaoAceito, CancellationToken.None);
        ConteudoCifradoDasMarcacoes marcacoes = await _cifrador.CifrarAsync(new ConteudoDasMarcacoes(Id, null, []), CancellationToken.None);
        TextoSensivelCifrado devolucao = await _cifrador.CifrarAsync(new ConteudoDaDevolucao(Id, TextoSensivel.Criar("motivo")), CancellationToken.None);

        await ConferirOutroRegistroAsync(() => _cifrador.DecifrarParecerAsync(OutroId, parecer, CancellationToken.None));
        await ConferirOutroRegistroAsync(() => _cifrador.DecifrarItemAsync(OutroId, item, CancellationToken.None));
        await ConferirOutroRegistroAsync(() => _cifrador.DecifrarMarcacoesAsync(OutroId, marcacoes, CancellationToken.None));
        await ConferirOutroRegistroAsync(() => _cifrador.DecifrarDevolucaoAsync(OutroId, devolucao, CancellationToken.None));
    }

    [Fact]
    public async Task Decifrar_ConteudoDeOutroTipo_FalhaSemMostrarOConteudo()
    {
        ConteudoCifradoDoParecer parecer = await _cifrador.CifrarAsync(new ConteudoDoParecer(Id, true, MotivoId, "texto reservado"), CancellationToken.None);

        (await FluentActions.Awaiting(() => _cifrador.DecifrarItemAsync(Id, parecer, CancellationToken.None))
            .Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().NotContain("reservado").And.NotContain(MotivoId.ToString());
    }

    [Fact]
    public async Task CifrarEDecifrar_QualquerConteudo_UsaAChaveDosDadosSensiveis()
    {
        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(NaoAceito, CancellationToken.None);
        await _cifrador.DecifrarItemAsync(Id, cifrado, CancellationToken.None);

        await _cifra.Received(1).EncryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
        await _cifra.Received(1).DecryptAsync(SelecaoEncryptionKeys.SensiveisAesGcm, Arg.Any<byte[]>(), CancellationToken.None);
    }

    private async Task ConferirItemAsync(ConteudoDoItemDoParecer original)
    {
        ConteudoCifradoDoParecer cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        (await _cifrador.DecifrarItemAsync(Id, cifrado, CancellationToken.None)).Should().BeEquivalentTo(original);
    }

    private async Task ConferirMarcacoesAsync(ConteudoDasMarcacoes original)
    {
        ConteudoCifradoDasMarcacoes cifrado = await _cifrador.CifrarAsync(original, CancellationToken.None);

        ConteudoDasMarcacoes lido = await _cifrador.DecifrarMarcacoesAsync(Id, cifrado, CancellationToken.None);

        lido.RegistroId.Should().Be(original.RegistroId);
        lido.EscolhaDaListaId.Should().Be(original.EscolhaDaListaId);
        lido.Marcacoes.Should().Equal(original.Marcacoes);
    }

    private static MarcacaoConferida[] ListaComAsMaioresChaves(int quantidade, RespostaDaConferencia resposta) =>
        [.. Enumerable.Range(1, quantidade).Select(numero =>
            new MarcacaoConferida($"item_{numero}_".PadRight(ChaveLocal.ComprimentoMaximo, 'a'), resposta))];

    private static async Task ConferirOutroRegistroAsync(Func<Task> decifrar) =>
        (await decifrar.Should().ThrowAsync<InvalidOperationException>()).WithMessage("O conteúdo cifrado pertence a outro registro.");
}

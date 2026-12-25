namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Convocacoes.ApoioDosPedidosDeReenvio;

public sealed class PessoaNosPedidosDeReenvioTests
{
    private const string Familia = "FAMILIA";
    private const string OutroGrupo = "DEPENDENTES";
    private const string NomeFamiliar = "NOME_MEMBRO_FAMILIA";
    private const string CampoFamiliar = "PARENTESCO_FAMILIAR";
    private readonly BancaDaEtapa _banca = BancasDaChamadaDeTeste.Banca("pre_analise", TipoDeBanca.Entrevista);
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private CenarioDoRascunhoDaConvocacao _cenario = null!;
    private Guid _motivo;

    [Theory(DisplayName = "Os pedidos de resposta e documento identificam a pessoa pelo nome ou pelo número")]
    [InlineData("Marina Exemplo", "Marina Exemplo")]
    [InlineData(null, "Integrante 1")]
    public async Task Handle_PedidosDaPessoa_MostraNomeOuNumero(string? nome, string esperado)
    {
        RegraDeComprovacao regra = PrepararFamilias();
        RegistrarPedidos(nome, [new(null, CampoFamiliar, "pessoa"), new(regra.DocumentoExigido!.Id, null, "pessoa")]);

        ItemPedidoDaPessoaDto[] itens = [.. (await LerAsync(_cenario, _motivos)).Value!.Pedidos.SelectMany(static p => p.Itens)];

        ItemPedidoDaPessoaDto resposta = itens.Single(static item => item.Dado is not null);
        ItemPedidoDaPessoaDto documento = itens.Single(static item => item.Documento is not null);
        resposta.Pessoa!.Rotulo.Should().Be(esperado);
        documento.Pessoa!.Rotulo.Should().Be(esperado);
        resposta.Dado!.GrupoCodigo.Should().Be(Familia);
    }

    [Fact(DisplayName = "Pessoas com o mesmo identificador em grupos diferentes recebem seus próprios títulos")]
    public async Task Handle_MesmoIdEmGruposDiferentes_MostraOTituloDeCadaGrupo()
    {
        RegraDeComprovacao regra = PrepararFamilias();
        RegistrarPedidos("Marina Exemplo", [new(null, CampoFamiliar, "pessoa"), new(regra.DocumentoExigido!.Id, null, "pessoa")], "José Exemplo");

        ItemPedidoDaPessoaDto[] itens = [.. (await LerAsync(_cenario, _motivos)).Value!.Pedidos.SelectMany(static p => p.Itens)];

        ItemPedidoDaPessoaDto resposta = itens.Single(static item => item.Dado is not null);
        ItemPedidoDaPessoaDto documento = itens.Single(static item => item.Documento is not null);
        resposta.Pessoa!.Rotulo.Should().Be("Marina Exemplo");
        documento.Pessoa!.Rotulo.Should().Be("José Exemplo");
    }

    [Fact]
    public async Task Handle_NomeIdentificador_MostraNomeNosItensDeRespostaEDocumento()
    {
        RegraDeComprovacao regra = PrepararFamilias("IDENTIFICADOR");
        ComprovanteInscricao comprovante = RegistrarPedidos(null,
            [new(null, CampoFamiliar, "pessoa"), new(regra.DocumentoExigido!.Id, null, "pessoa")]);
        DevolverNomeAoReler(comprovante, "Marina Exemplo");

        ItemPedidoDaPessoaDto[] itens = [.. (await LerAsync(_cenario, _motivos)).Value!.Pedidos.SelectMany(static p => p.Itens)];

        itens.Should().HaveCount(2);
        itens.Single(static item => item.Dado is not null).Pessoa!.Rotulo.Should().Be("Marina Exemplo");
        itens.Single(static item => item.Documento is not null).Pessoa!.Rotulo.Should().Be("Marina Exemplo");
        await _cenario.Comprovantes.Received(1).ObterPorIdAsync(_cenario.InscricaoId, comprovante.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PedidoDaPessoaCandidata_NaoReleComprovante()
    {
        PrepararFamilias();
        RegistrarPedidos(null, [new(null, CenarioDoRascunhoDaConvocacao.Dado, null)]);

        await LerAsync(_cenario, _motivos);

        await _cenario.Comprovantes.DidNotReceive().ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_EnvioConferidoEOutroMaisRecente_PrefereNomeDoConferido()
    {
        RegraDeComprovacao regra = PrepararFamilias("IDENTIFICADOR");
        ComprovanteInscricao conferido = RegistrarPedidos(null,
            [new(null, CampoFamiliar, "pessoa"), new(regra.DocumentoExigido!.Id, null, "pessoa")]);
        ComprovanteInscricao recente = ComprovanteComFamilias(null, null, CenarioDoRascunhoDaConvocacao.Inicio);
        _cenario.Comprovantes.ListarDaInscricaoAsync(_cenario.InscricaoId, Arg.Any<CancellationToken>()).Returns([conferido, recente]);
        DevolverNomeAoReler(conferido, "Marina Exemplo");
        DevolverNomeAoReler(recente, "José Exemplo");

        ItemPedidoDaPessoaDto[] itens = [.. (await LerAsync(_cenario, _motivos)).Value!.Pedidos.Single().Itens];

        itens.Should().HaveCount(2).And.OnlyContain(static item => item.Pessoa!.Rotulo == "Marina Exemplo");
    }

    private RegraDeComprovacao PrepararFamilias(string classificacao = "PESSOAL")
    {
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoExigidoDeTeste.Novo().Criar().Value!, 0, grupoDoFormularioParaRepeticao: OutroGrupo).Value!;
        _cenario = new CenarioDoRascunhoDaConvocacao(ComAEtapaDaBanca(VersaoComFamilias(regra, classificacao), _banca));
        _cenario.ConvocacaoPedida = _cenario.ConvocacaoId;
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "DOCUMENTO_ILEGIVEL", "Documento ilegível", null, SentidoDoMotivo.Desfavoravel)).Value!;
        _motivos.ListarDaVersaoPublicadaAsync(default, default, default).ReturnsForAnyArgs(
            [MotivoDeDecisaoDoProcesso.Copiar(_cenario.ProcessoId, LugarDaDecisao.DaEtapa(Guid.CreateVersion7()), origem, 1, null)]);
        _motivo = origem.Id;
        return regra;
    }

    private static EnvelopeReidratado VersaoComFamilias(RegraDeComprovacao regra, string classificacao)
    {
        EnvelopeReidratado simples = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new FormularioDaInscricaoDeTeste(CenarioDoRascunhoDaConvocacao.Formulario, true, [CenarioDoRascunhoDaConvocacao.Dado], []),
            new FormularioDaInscricaoDeTeste(FormularioDeTeste.CodigoDaInscricao, true, [], []));
        ConfiguracaoPublicada versao = simples.Configuracao;
        GrupoColetado familia = Grupo(Familia, CampoFamiliar, versao.Coleta.Formularios[0], classificacao);
        GrupoColetado dependentes = Grupo(OutroGrupo, "PARENTESCO_DEPENDENTE", versao.Coleta.Formularios[1], classificacao);
        ConfiguracaoPublicada coleta = ConfiguracaoPublicadaDeTeste.ComColeta(versao,
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(versao.Coleta.Itens, [familia, dependentes]),
                [familia, dependentes], versao.Coleta.Formularios, versao.Coleta.TermosExigidos, [], [], null));
        return new(ConfiguracaoPublicadaDeTeste.ComExigencias(coleta, [regra]), simples.Dados,
            simples.HashDocumento, simples.FusoHorario, null, null, simples.DadosDeCatalogo);
    }

    private static GrupoColetado Grupo(string codigo, string campo, FormularioProcesso formulario, string classificacao) =>
        GrupoColetadoDeTeste.Agrupando(codigo, 1).NaSecao(FormularioDeTeste.Secao).ComOcorrencias(1, null)
            .ComCampos([DadoColetadoDeTeste.Coletando(campo, 0).Construir(),
                DadoColetadoDeTeste.Coletando(NomeFamiliar, 1).DeTexto("LIVRE").ComClassificacao(classificacao).Construir()])
            .NoFormulario(formulario).Construir();

    private ComprovanteInscricao RegistrarPedidos(string? nome, ItemDoPedido[] itens, string? outroNome = null)
    {
        ComprovanteInscricao comprovante = ComprovanteComFamilias(nome, outroNome);
        DesignacaoNaBanca designacao = Avaliadora();
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]), null,
            [new(CenarioDoRascunhoDaConvocacao.Formulario, comprovante.Id, [.. itens.Select(ItemCifrado)])], []);
        ConclusaoDaPreAnalise conclusao = Assumida(_cenario, _banca, designacao).ConcluirPreAnalise(designacao, cifrada, [comprovante.Id], null,
            CenarioDoRascunhoDaConvocacao.Inicio.AddHours(1)).Value!;
        Registrar(_cenario, _banca, _motivo, [comprovante], conclusao);
        return comprovante;
    }

    private ComprovanteInscricao ComprovanteComFamilias(string? nome, string? outroNome, DateTimeOffset? instante = null)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new()
        {
            [Familia] = [Pessoa(nome)],
            [OutroGrupo] = [Pessoa(outroNome ?? nome)],
        };
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.Criar(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), new Dictionary<string, JsonElement>(), grupos, []);
        return ComprovanteInscricao.Emitir(_cenario.InscricaoId, "000123",
            instante ?? CenarioDoRascunhoDaConvocacao.Inicio.AddDays(-20), preenchimento, new Dictionary<string, JsonElement>(), [],
            ModalidadesDoEnvio.DoComprovante(null, null));
    }

    private void DevolverNomeAoReler(ComprovanteInscricao comprovante, string nome)
    {
        ComprovanteInscricao relido = ComprovanteComFamilias(null, null, comprovante.Instante);
        DocumentoDeRecursoDeTeste.Preencher(relido, static entidade => entidade.Id, comprovante.Id);
        relido.RestaurarSensiveis(new Dictionary<string, JsonElement>
        {
            [new CodigoDoDadoNaOcorrencia(Familia, "pessoa", NomeFamiliar).Codigo] = JsonSerializer.SerializeToElement(nome),
            [new CodigoDoDadoNaOcorrencia(OutroGrupo, "pessoa", NomeFamiliar).Codigo] = JsonSerializer.SerializeToElement(nome),
        });
        _cenario.Comprovantes.ObterPorIdAsync(_cenario.InscricaoId, comprovante.Id, Arg.Any<CancellationToken>()).Returns(relido);
    }

    private static OcorrenciaDeGrupoInscricao Pessoa(string? nome) => new("pessoa", nome is null
        ? new Dictionary<string, JsonElement>()
        : new Dictionary<string, JsonElement> { [NomeFamiliar] = JsonSerializer.SerializeToElement(nome) });

    private static ItemCifradoDoPedido ItemCifrado(ItemDoPedido item) =>
        new(Guid.CreateVersion7(), item, ConteudoCifradoDoParecer.Reidratar([1]), Resumo(null));
}

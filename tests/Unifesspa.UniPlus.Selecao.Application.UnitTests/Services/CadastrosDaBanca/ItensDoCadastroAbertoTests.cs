namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

public sealed class ItensDoCadastroAbertoTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O item entregue traz a exigência que o identifica e a data do envio de onde o documento veio")]
    public async Task ItemEntregue_TrazExigenciaEEnvioDeOrigem()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));
        _cenario.Entregar(_cenario.Inscricao, regra);

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(cadastro);

        ItemDoCadastroDto item = obtido.Itens.Should().ContainSingle().Subject;
        item.Should().BeEquivalentTo(Esperado(cadastro, regra.DocumentoExigido!), opcoes => opcoes.ExcludingMissingMembers());
        (item.Envio, item.Pessoa, item.Situacao.Codigo).Should().Be((new EnvioDoItemDto(_cenario.Inscricao.Instante), null, "ENTREGUE"));
        obtido.EnviadoEm.Should().BeNull();
    }

    [Fact(DisplayName = "O item entregue traz os arquivos verificados, com o número que a pessoa candidata vê, o formato e o tamanho")]
    public async Task ItemEntregue_TrazOsArquivos()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));
        ArquivoDaApresentacao arquivo = _cenario.Entregar(_cenario.Inscricao, regra).Single();

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        ArquivoDoItemDto doItem = item.Arquivos.Should().ContainSingle().Subject;
        (doItem.ArquivoId, doItem.Rotulo, doItem.Formato.Codigo, doItem.TamanhoBytes).Should().Be((arquivo.Id, "Arquivo 1", "PDF", 2048L));
    }

    private static object Esperado(CadastroALer cadastro, DocumentoExigido exigencia) => new
    {
        ItemId = (Guid?)ItemDaAnalise.IdentificadorDe(cadastro.AvaliacaoId, exigencia.Id, null),
        Exigencia = new ExigenciaDoItemDto(exigencia.Id, exigencia.TipoDocumentoNome),
        FormularioCodigo = exigencia.FormularioCodigo.Valor,
        Obrigatoria = true,
        Dispensada = false,
        Indefinida = false,
    };

    [Fact(DisplayName = "O cadastro traz o envio mais recente desta convocação, e cada item o envio de onde o documento veio")]
    public async Task EnvioDaConvocacao_DataNoCadastroENoItem()
    {
        RegraDeComprovacao daInscricao = DaEtapa();
        RegraDeComprovacao daConvocacao = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(daInscricao, daConvocacao));
        _cenario.Entregar(_cenario.Inscricao, daInscricao);
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(cadastro);
        _cenario.Entregar(envio, daConvocacao);

        ItensDoCadastro obtido = await _cenario.ListarItensAsync(cadastro);

        obtido.EnviadoEm.Should().Be(envio.Instante);
        obtido.Itens.Select(static item => item.Envio!.EnviadoEm).Should().Equal(_cenario.Inscricao.Instante, envio.Instante);
    }

    [Theory(DisplayName = "Sem arquivo, só o documento obrigatório tem identificador para a banca decidir, e não há arquivo nem envio")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemNaoEntregue_IdentificadorSoNoObrigatorio(bool obrigatorio)
    {
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).ComObrigatorio(obrigatorio).Criar().Value!, 0).Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        item.Situacao.Codigo.Should().Be("NAO_ENTREGUE");
        item.ItemId.HasValue.Should().Be(obrigatorio);
        (item.Arquivos, item.Envio).Should().Be((null, null));
    }

    [Fact(DisplayName = "Sem arquivo, o documento que não é obrigatório tem identificador quando a falta dele elimina a pessoa do processo")]
    public async Task ItemNaoEntregue_NaoObrigatorioQueElimina_TemIdentificador()
    {
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id)
            .ComObrigatorio(false).ComConsequencia("ELIMINA_DO_PROCESSO").Criar().Value!, 0).Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.Obrigatoria, item.Situacao.Codigo, item.ItemId.HasValue).Should().Be((false, "NAO_ENTREGUE", true));
    }

    [Fact(DisplayName = "O documento dispensado por outro do grupo aparece como dispensado e sem identificador")]
    public async Task ItemDispensado_SemIdentificador()
    {
        RegraDeComprovacao daEtapa = DaEtapa();
        RegraDeComprovacao outra = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(
            RegraDeComprovacao.ReidratarGrupo(Guid.CreateVersion7(), 0, new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), [], [daEtapa, outra], null)));
        _cenario.Entregar(_cenario.Inscricao, outra);

        IReadOnlyList<ItemDoCadastroDto> itens = (await _cenario.ListarItensAsync(cadastro)).Itens;

        ItemDoCadastroDto dispensado = itens.Single(item => item.Exigencia.Id == daEtapa.DocumentoExigido!.Id);
        (dispensado.Dispensada, dispensado.ItemId, dispensado.Situacao.Codigo).Should().Be((true, null, "NAO_ENTREGUE"));
    }

    [Theory(DisplayName = "A exigência obrigatória que ainda não se sabe se vale conta como as outras: tem identificador com ou sem arquivo")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExigenciaIndefinida_ContaComOuSemArquivo(bool entregue)
    {
        RegraDeComprovacao regra = DaEtapa((CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA"));
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));
        if (entregue) _cenario.Entregar(_cenario.Inscricao, regra);

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.Indefinida, item.Obrigatoria, item.ItemId.HasValue, item.Situacao.Codigo)
            .Should().Be((true, true, true, entregue ? "ENTREGUE" : "NAO_ENTREGUE"));
    }

    [Theory(DisplayName = "O item diz que datas o parecer informa ao aceitar o documento")]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ItemADecidir_DizAsDatasQueOParecerInforma(bool comPrazoDeEmissao, bool comValidade)
    {
        PrazoDeEmissaoBuilder prazo = new();
        ValidadeDoDocumentoBuilder validade = new();
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id)
            .ComPrazoDeEmissao((comPrazoDeEmissao ? prazo : prazo.SemPrazo()).Construir())
            .ComValidade((comValidade ? validade : validade.NaoExige()).Construir()).Criar().Value!, 0).Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));

        ItemDoCadastroDto item = (await _cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.PedeDataDeEmissao, item.PedeDataDeVencimento).Should().Be((comPrazoDeEmissao, comValidade));
    }

    [Fact(DisplayName = "Sem saber se a pessoa passa pela etapa, o documento que falta não tem identificador")]
    public async Task PublicoIndefinido_NaoEntregueSemIdentificador()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        CadastroALer cadastro = await cenario.ConvocarAsync(
            cenario.Processo.Publicar([cenario.Etapa], Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal)));

        ItemDoCadastroDto item = (await cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.Situacao.Codigo, item.Indefinida, item.ItemId).Should().Be(("NAO_ENTREGUE", true, null));
    }

    [Fact(DisplayName = "Sem saber se a pessoa passa pela etapa, o documento entregue sai sem acesso: sem arquivo, sem envio e sem identificador")]
    public async Task PublicoIndefinido_EntregueSemAcesso()
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        RegraDeComprovacao regra = Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer cadastro = await cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regra));
        ArquivoDaApresentacao arquivo = cenario.Entregar(cenario.Inscricao, regra).Single();

        ItemDoCadastroDto item = (await cenario.ListarItensAsync(cadastro)).Itens.Should().ContainSingle().Subject;

        (item.Situacao.Codigo, item.Indefinida, item.ItemId, item.Arquivos, item.Envio).Should().Be(("ENTREGUE_SEM_ACESSO", true, null, null, null));
        JsonSerializer.Serialize(item, JsonSerializerOptions.Web).Should()
            .NotContain("arquivos").And.NotContain("envio").And.NotContain("tamanho").And.NotContain(arquivo.Id.ToString());
    }

    [Fact(DisplayName = "O item não leva o resumo do conteúdo nem campo nulo, só os campos que têm valor")]
    public async Task ItemSerializado_SemResumoDoConteudoNemNulo()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(regra));
        ArquivoDaApresentacao arquivo = _cenario.Entregar(_cenario.Inscricao, regra).Single();

        string resposta = JsonSerializer.Serialize((await _cenario.ListarItensAsync(cadastro)).Itens, JsonSerializerOptions.Web);

        resposta.Should().NotContain(arquivo.HashSha256!).And.NotContain("sha").And.NotContain("url").And.NotContain("null").And.NotContain("pessoa");
        using JsonDocument documento = JsonDocument.Parse(resposta);
        documento.RootElement[0].GetProperty("arquivos")[0].EnumerateObject().Select(static campo => campo.Name)
            .Should().Equal("arquivoId", "rotulo", "formato", "tamanhoBytes");
    }

    [Fact(DisplayName = "O documento de cada pessoa da família é um item, com o rótulo que o formulário dá a ela")]
    public async Task PessoasDaFamilia_RotuloEIdentificadorPorPessoa()
    {
        _cenario.Processo.FamiliaIncluiCandidato = true;
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComMembro("eu", CandidatoComoMembro.ProprioCandidato, "2008-01-01")
            .ComMembro("m-2", "IRMAO", "2010-01-01");
        RegraDeComprovacao porPessoa = PorMembro(CenarioDosDadosAnalisados.Familia, _cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(porPessoa));

        IReadOnlyList<ItemDoCadastroDto> itens = (await _cenario.ListarItensAsync(cadastro)).Itens;

        itens.Select(static item => item.Pessoa).Should().Equal(
            DaFamilia("m-1", "Integrante 1") with { Nome = CenarioDosDadosAnalisados.NomeDeQuemEDaFamilia },
            DaFamilia("eu", "Pessoa candidata"),
            DaFamilia("m-2", "Integrante 2") with { Nome = CenarioDosDadosAnalisados.NomeDeQuemEDaFamilia });
        itens.Select(static item => item.ItemId).Should().OnlyHaveUniqueItems().And.NotContainNulls();
    }

    [Fact(DisplayName = "O documento ligado a outra etapa ou só à fase não é item desta banca")]
    public async Task DocumentoForaDaEtapa_NaoEItem()
    {
        RegraDeComprovacao daEtapa = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(daEtapa,
            Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Pessoal), Exigir(null, ClassificacaoDeProtecao.Pessoal)));

        (await _cenario.ListarItensAsync(cadastro)).Itens.Select(static item => item.Exigencia.Id).Should().Equal(daEtapa.DocumentoExigido!.Id);
    }

    private static PessoaDoItemDto DaFamilia(string ocorrenciaId, string rotulo) => new(ocorrenciaId, rotulo) { GrupoCodigo = CenarioDosDadosAnalisados.Familia };

    private Guid Publicar(params RegraDeComprovacao[] regras) => _cenario.Processo.Publicar([_cenario.Etapa], regras);

    private RegraDeComprovacao DaEtapa(params (string Dado, object Valor)[] alternativas) =>
        Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, alternativas);
}

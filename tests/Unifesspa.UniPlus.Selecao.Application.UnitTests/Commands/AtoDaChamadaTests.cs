namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>O ato de convocação que publica uma chamada: que item do edital ele cumpre, o que o recusa e o que fica registrado.</summary>
public sealed class AtoDaChamadaTests
{
    private static readonly Guid Chamada = Guid.CreateVersion7();
    private static readonly Guid Versao = Guid.CreateVersion7();

    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();
    private readonly List<AtoDoProcesso> _registrados = [];
    private AtoNormativoPublicado? _entregue;
    private FaseCronograma _fase = null!;
    private DocumentoAPublicar _pdf = null!;

    public AtoDaChamadaTests()
    {
        _cenario.Congelado = new TipoDeAtoCongelado(Materia, "Convocação", UnicoPorObjeto: false, EhResultado: false, CongelaConfiguracao: false);
        _cenario.Registro.RegistrarAsync(Arg.Do<AtoNormativoPublicado>(a => _entregue = a), Arg.Any<CancellationToken>()).Returns(Result.Success());
        _cenario.Atos.AdicionarAsync(Arg.Do<AtoDoProcesso>(_registrados.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        NaFase("HABILITACAO", Convocacao());
    }

    [Fact(DisplayName = "O ato cumpre o item sem papel da fase, ligado à chamada e à versão, em nome da unidade da fase, e nada é gravado")]
    public async Task Registrar_ItemSemPapel_LigaOAtoAChamada()
    {
        Result<IReadOnlyList<object>> resposta = await RegistrarAsync(Chamada);

        AtoDoProcesso ato = _registrados.Should().ContainSingle().Subject;
        ato.PublicacaoComContexto!.Contexto.Should().Be(new ContextoDaPublicacao(Chamada, Versao));
        ato.OcorrenciaDaPublicacao!.ItemDoEdital.Should().Be(ChaveDoItem());
        ato.CicloDaPublicacao.Should().Be(1);
        _entregue!.Orgao.Should().Be("CGA");
        resposta.Value.Should().Equal(new CopiarDocumentosDoAtoAoAcervo(_cenario.ProcessoId, ato.Id));
        await _cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A convocação não abre prazo de recurso")]
    public async Task Registrar_Convocacao_NaoAbrePrazo()
    {
        await RegistrarAsync(Chamada);

        _cenario.Prazos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada chamada publica o mesmo item outra vez, sem substituir a convocação da anterior")]
    public async Task Registrar_DuasChamadas_NenhumaSubstituiAOutra()
    {
        await RegistrarAsync(Chamada);
        await RegistrarAsync(Guid.CreateVersion7());

        _registrados.Should().HaveCount(2).And.OnlyContain(ato => ato.CicloDaPublicacao == 1 && ato.IdDaPublicacaoSubstituida == null);
        _registrados.Select(ato => ato.OcorrenciaDaPublicacao).Should().OnlyHaveUniqueItems();
    }

    [Fact(DisplayName = "Fase sem o item e ato sem dado nenhum são recusados juntos, a forma primeiro")]
    public async Task Conferir_SemItemESemDados_SomaNaOrdem()
    {
        NaFase("HABILITACAO");

        IReadOnlyList<FieldError> recusas = await ConferirAsync(new(_cenario.ProcessoId, _fase.Id, null, null, null, null, [new(null, null)]));

        Codigos(recusas).Should().Equal(
            ("dataDoAto", CodigosDeValidacao.Obrigatorio),
            ("assinante", CodigosDeValidacao.Obrigatorio),
            ("documentoPrincipalId", CodigosDeValidacao.Obrigatorio),
            ("anexos[0].documentoId", CodigosDeValidacao.Obrigatorio),
            (null, AtoDoProcessoErrorCodes.ConvocacaoNaoDeclarada));
    }

    [Fact(DisplayName = "Fase com dois itens sem papel é recusada: não há como saber qual é a convocação")]
    public async Task Conferir_DoisItensSemPapel_Recusa()
    {
        NaFase("HABILITACAO", Convocacao(), ProdutoDaFase.Criar("COMUNICADO", null));

        Codigos(await ConferirAsync(Pedido())).Should().Equal((null, AtoDoProcessoErrorCodes.ConvocacaoDeclaradaMaisDeUmaVez));
    }

    [Fact(DisplayName = "Preliminar e definitivo da fase não contam como convocação")]
    public async Task Conferir_ComPreliminarEDefinitivo_AchaSoAConvocacao()
    {
        NaFase(
            "HABILITACAO", ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Preliminar), Convocacao(),
            ProdutoDaFase.Criar("RESULTADO", PapelDaPublicacaoPrevista.Definitivo));

        (await ConferirAsync(Pedido())).Should().BeEmpty();
    }

    [Fact(DisplayName = "Forma, item e documento recusados voltam juntos, nesta ordem")]
    public async Task Conferir_FormaItemEDocumento_SomaNaOrdem()
    {
        NaFase("HABILITACAO");

        Codigos(await ConferirAsync(Pedido() with { Assinante = " ", DocumentoPrincipalId = Guid.CreateVersion7() })).Should().Equal(
            ("assinante", CodigosDeValidacao.Obrigatorio),
            (null, AtoDoProcessoErrorCodes.ConvocacaoNaoDeclarada),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado));
    }

    [Fact(DisplayName = "Sem página pública do processo, a versão do edital e os documentos não são lidos")]
    public async Task Conferir_ProcessoNaoDivulgado_RecusaSoOProcesso()
    {
        NaFase("HABILITACAO");
        _cenario.Divulgados.ObterParaMutacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns((CertameDivulgado?)null);

        Codigos(await ConferirAsync(Pedido())).Should().Equal((null, AtoDoProcessoErrorCodes.CertameNaoDivulgado));
    }

    [Fact(DisplayName = "Número, data e assinante que o registro do ato não guarda são recusados, e não viram erro inesperado")]
    public async Task Conferir_ValoresQueORegistroNaoGuarda_Recusa()
    {
        PedidoDoAtoDaChamada pedido = Pedido() with
        {
            Numero = new string('1', AtoDoProcesso.NumeroMaxLength + 1),
            DataDoAto = default(DateOnly),
            Assinante = new string('a', AtoDoProcesso.AssinanteMaxLength + 1),
        };

        Codigos(await ConferirAsync(pedido)).Should().Equal(
            ("numero", CodigosDeValidacao.Tamanho),
            ("dataDoAto", CodigosDeValidacao.Regra),
            ("assinante", CodigosDeValidacao.Tamanho));
    }

    [Fact(DisplayName = "Tipo que congela a configuração não serve de convocação")]
    public async Task Conferir_TipoQueCongela_Recusa()
    {
        _cenario.Congelado = _cenario.Congelado with { CongelaConfiguracao = true };

        Codigos(await ConferirAsync(Pedido())).Should().Equal((null, AtoDoProcessoErrorCodes.TipoCongelaConfiguracao));
    }

    [Fact(DisplayName = "O arquivo da unidade dona, sem permissão nela, e o de outra fase têm a mesma recusa do arquivo inexistente")]
    public async Task Conferir_ArquivoQueNaoEDaFase_RecusaComoInexistente()
    {
        DocumentoAPublicar[] alheios = [Documento(faseId: null), Documento(Guid.CreateVersion7())];
        _cenario.NoProcesso(alheios);
        _cenario.NaDona(ResultadoDoAcesso.Negado);

        FieldError inexistente = (await ConferirAsync(Pedido() with { DocumentoPrincipalId = Guid.CreateVersion7() })).Should().ContainSingle().Subject;

        inexistente.Error.Code.Should().Be(AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
        foreach (DocumentoAPublicar alheio in alheios)
        {
            (await ConferirAsync(Pedido() with { DocumentoPrincipalId = alheio.Id })).Should().Equal(inexistente);
        }
    }

    [Fact(DisplayName = "O registro confere outra vez: recusado, nada entra na gravação")]
    public async Task Registrar_ComRecusa_NaoRegistra()
    {
        Result<IReadOnlyList<object>> resposta = await _cenario.AtoDaChamada()
            .RegistrarAsync(Pedido() with { DocumentoPrincipalId = Guid.CreateVersion7() }, Chamada, Versao);

        resposta.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.DocumentoNaoEncontrado);
        _registrados.Should().BeEmpty();
        _entregue.Should().BeNull();
    }

    [Fact(DisplayName = "A recusa do registro central volta a quem chama, que é quem descarta o que ainda não gravou")]
    public async Task Registrar_CentralRecusa_NaoDescarta()
    {
        DomainError recusa = new("AtoNormativo.Recusado", "Recusado.");
        _cenario.Registro.RegistrarAsync(Arg.Any<AtoNormativoPublicado>(), Arg.Any<CancellationToken>()).Returns(Result.Failure(recusa));

        Result<IReadOnlyList<object>> resposta = await RegistrarAsync(Chamada);

        resposta.Error.Should().Be(recusa);
        _cenario.UnitOfWork.DidNotReceive().DescartarAlteracoesNaoSalvas();
    }

    [Fact(DisplayName = "Instante que não se resolve é falha do servidor, e não recusa do pedido")]
    public async Task Conferir_InstanteNaoResolvido_Falha()
    {
        ResolvedorFusoIndisponivelDeTeste fuso = new();

        Result<IReadOnlyList<FieldError>> resposta = await _cenario.AtoDaChamada(fuso).ConferirAsync(Pedido() with { Assinante = null });

        resposta.IsFailure.Should().BeTrue();
        resposta.Errors.Should().ContainSingle();
    }

    [Fact(DisplayName = "O conflito que a gravação encontra no item da chamada é o item já publicado")]
    public void Traduzir_ItemDaChamadaJaGravado_RecusaComoPublicado() =>
        _cenario.AtoDaChamada().TraduzirConflitoDaGravacao(ExcecaoDeBancoDeTeste.ViolacaoDeUnicidade("ux_publicacoes_com_contexto_ocorrencia"))!.Code
            .Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);

    [Fact(DisplayName = "O conflito do registro central é traduzido por ele, e o que não é do ato não tem tradução")]
    public void Traduzir_OutrosConflitos_DelegaOuDevolveNulo()
    {
        DomainError doCentral = new("AtoNormativo.Recusado", "Recusado.");
        Exception conflito = ExcecaoDeBancoDeTeste.ViolacaoDeUnicidade("ux_do_registro_central");
        _cenario.Registro.TraduzirConflitoDaGravacao(conflito).Returns(doCentral);

        _cenario.AtoDaChamada().TraduzirConflitoDaGravacao(conflito).Should().Be(doCentral);
        _cenario.AtoDaChamada().TraduzirConflitoDaGravacao(ExcecaoDeBancoDeTeste.ViolacaoDeUnicidade("ux_chamadas_processo_fase_numero")).Should().BeNull();
    }

    [Fact(DisplayName = "A convocação de uma fase em chamadas não se publica sozinha")]
    public Task PublicarSozinha_FaseEmChamadas_Recusa() =>
        _cenario.DeveRecusar(_cenario.Comando(_fase.Produtos.Single().Id), AtoDoProcessoErrorCodes.PublicadoComAChamada);

    [Theory(DisplayName = "Em fase sem chamadas, o item continua a sair pela publicação de item")]
    [InlineData("HOMOLOGACAO_INSCRICOES", null)]
    [InlineData("HOMOLOGACAO_INSCRICOES", PapelDaPublicacaoPrevista.Preliminar)]
    public async Task PublicarSozinho_OutroItem_Publica(string fase, PapelDaPublicacaoPrevista? papel)
    {
        NaFase(fase, ProdutoDaFase.Criar(Materia, papel));

        (await _cenario.Publicar(_cenario.Comando(_fase.Produtos.Single().Id))).Resposta.IsSuccess.Should().BeTrue();
    }

    private static ProdutoDaFase Convocacao() => ProdutoDaFase.Criar(Materia, null);

    private void NaFase(string codigo, params ProdutoDaFase[] produtos)
    {
        _fase = Fase(codigo, 1, UnidadesDeTeste.Cga, produtos);
        _cenario.Cronograma(_fase);
        _pdf = _cenario.NoProcesso(Documento(_fase.Id), _cenario.Principal);
    }

    private string ChaveDoItem() => IdentidadeDoItemDoEdital.DaFase(_fase, _fase.Produtos.Single()).Chave;

    private PedidoDoAtoDaChamada Pedido() =>
        new(_cenario.ProcessoId, _fase.Id, "5/2027", DataDoAto, "Diretor do CEPS", _pdf.Id, []);

    private async Task<IReadOnlyList<FieldError>> ConferirAsync(PedidoDoAtoDaChamada pedido) =>
        (await _cenario.AtoDaChamada().ConferirAsync(pedido)).Value!;

    private Task<Result<IReadOnlyList<object>>> RegistrarAsync(Guid chamadaId) =>
        _cenario.AtoDaChamada().RegistrarAsync(Pedido(), chamadaId, Versao);

    private static IEnumerable<(string?, string)> Codigos(IReadOnlyList<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));
}

namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A lista assinada que a publicação do resultado de uma chamada exige, e o que nela a recusa.</summary>
public sealed class ListaNaPublicacaoDoResultadoDaChamadaTests
{
    private const string Lista = "documentoDoResultadoId";

    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact(DisplayName = "O ato leva o PDF assinado e a planilha como anexos, com os nomes de quem assina gravados na lista")]
    public async Task Publicar_ListaAssinada_LevaOsArquivosEOsNomesAoAto()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        ListaAssinadaDeTeste lista = _cenario.ListaDe(chamada);

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(_cenario.Pedido(chamada));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        AtoDoProcesso ato = _cenario.AtosGravados.Should().ContainSingle().Subject;
        ato.Assinante.Should().Be(CenarioDaPublicacaoDoResultadoDaChamada.Assinante);
        ato.Anexos.Select(static anexo => anexo.DocumentoAPublicarId).Should().Equal(lista.Assinado.Id, lista.Planilha.Id);
    }

    [Fact(DisplayName = "Sem a lista informada, nada é publicado, mesmo com tudo concluído")]
    public async Task Publicar_SemLista_Recusa()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(
            _cenario.Pedido(chamada) with { DocumentoDoResultadoId = null, ArquivosAssinados = null });

        Resumo(recusas).Should().Equal((Lista, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado));
        NadaFoiGravado();
    }

    [Theory(DisplayName = "A lista de outra chamada, a que não ficou pronta e a que ficou velha são recusadas")]
    [InlineData("outra-chamada", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData("em-geracao", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData("dados-mudaram", PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    [InlineData("origem-mudou", PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    [InlineData("substituida", PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    public async Task Publicar_ListaQueNaoVale_Recusa(string caso, string codigo)
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = Estragar(caso, chamada, _cenario.Pedido(chamada));

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(pedido);

        Resumo(recusas).Should().Equal((Lista, codigo));
        NadaFoiGravado();
    }

    [Fact(DisplayName = "Sem o PDF assinado de uma parte, a publicação é recusada")]
    public async Task Publicar_SemAssinado_Recusa()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(_cenario.Pedido(chamada) with { ArquivosAssinados = [] });

        Resumo(recusas).Should().Equal((Lista, PublicacaoDoResultadoErrorCodes.SemArquivoAssinado));
        NadaFoiGravado();
    }

    [Fact(DisplayName = "O assinado trocado por um envio posterior é recusado")]
    public async Task Publicar_AssinadoSubstituido_Recusa()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = _cenario.Pedido(chamada);
        _cenario.ArquivosDasListas.Add(ListaAssinadaDeTeste.Assinar(_cenario.ListaDe(chamada).Pdf, _cenario.Chamadas.Agora.AddMinutes(1)));

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(pedido);

        Resumo(recusas).Should().Equal(("arquivosAssinados[0].assinadoId", PublicacaoDoResultadoErrorCodes.ArquivoAssinadoSubstituido));
        NadaFoiGravado();
    }

    [Theory(DisplayName = "O arquivo da lista que foi apagado recusa a publicação")]
    [InlineData(FormatoDeDocumento.Pdf)]
    [InlineData(FormatoDeDocumento.Ods)]
    public async Task Publicar_ArquivoApagado_Recusa(FormatoDeDocumento formato)
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = _cenario.Pedido(chamada);
        ListaAssinadaDeTeste lista = _cenario.ListaDe(chamada);
        _cenario.ArquivosDasListas.Remove(formato == FormatoDeDocumento.Pdf ? lista.Pdf : lista.Planilha);

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(pedido);

        Resumo(recusas).Should().Equal((Lista, PublicacaoDoResultadoErrorCodes.ArquivoApagado));
        NadaFoiGravado();
    }

    [Fact(DisplayName = "O erro de forma, a falta do assinado e a política não confirmada saem juntos, na ordem das conferências")]
    public async Task Publicar_ErrosIndependentes_SaemJuntos()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(ComErrosIndependentes(chamada));

        Resumo(recusas).Should().Equal(
            ("dataDoAto", CodigosDeValidacao.Obrigatorio),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            (Lista, PublicacaoDoResultadoErrorCodes.SemArquivoAssinado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
        NadaFoiGravado();
    }

    [Fact(DisplayName = "Com análise por concluir, sai só essa causa, e a lista não é conferida")]
    public async Task Publicar_AnalisePendente_NaoConfereALista()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = _cenario.Pedido(chamada);
        _cenario.ConvocarNaBanca(chamada);
        _cenario.Chamadas.Origem.Resumo = "dados-que-mudaram";

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(pedido);

        recusas.Select(static recusa => recusa.Error.Code).Should().Equal(ResultadoDaChamadaErrorCodes.AvaliacaoPendente);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default);
        NadaFoiGravado();
    }

    [Fact(DisplayName = "Quem não tem a permissão é recusado antes de a lista ser lida")]
    public async Task Publicar_SemPermissao_NaoLeALista()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = _cenario.Pedido(chamada);
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);

        Result<AtoPublicadoDto> resposta = await _cenario.PublicarAsync(pedido);

        resposta.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default);
        NadaFoiGravado();
    }

    [Fact(DisplayName = "A lista com mais arquivos do que o ato aceita é recusada")]
    public async Task Publicar_ArquivosDemais_Recusa()
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        PublicarResultadoPreliminarDaChamadaCommand pedido = ComDozePartes(chamada, _cenario.Pedido(chamada));

        IReadOnlyList<FieldError> recusas = await _cenario.RecusasAsync(pedido);

        Resumo(recusas).Should().Equal((Lista, AtoDoProcessoErrorCodes.QuantidadeDeAnexosExcedida));
        NadaFoiGravado();
    }

    [Theory(DisplayName = "A conferência mostra o que na lista impede publicar, com o código que a publicação devolveria")]
    [InlineData("sem-lista", PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado)]
    [InlineData("dados-mudaram", PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado)]
    [InlineData("sem-assinado", PublicacaoDoResultadoErrorCodes.SemArquivoAssinado)]
    [InlineData("apagado", PublicacaoDoResultadoErrorCodes.ArquivoApagado)]
    [InlineData("pronta", null)]
    [InlineData("analise-pendente", ResultadoDaChamadaErrorCodes.AvaliacaoPendente)]
    public async Task Conferencia_Lista_MostraOImpedimento(string caso, string? codigo)
    {
        ChamadaPublicadaView chamada = ChamadaConcluida();
        Preparar(caso, chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = (await _cenario.Chamadas.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamada.ChamadaId, _cenario.ProdutoId), CancellationToken.None)).Value!;

        conferencia.Impedimentos.Select(static impedimento => impedimento.Codigo).Should().Equal(codigo is null ? [] : [codigo]);
    }

    private PublicarResultadoPreliminarDaChamadaCommand ComErrosIndependentes(ChamadaPublicadaView chamada) => _cenario.Pedido(chamada) with
    {
        DataDoAto = null,
        DocumentoPrincipalId = Guid.CreateVersion7(),
        ArquivosAssinados = [],
        PoliticaDeDivulgacaoConfirmada = false,
    };

    private void Preparar(string caso, ChamadaPublicadaView chamada)
    {
        if (caso == "sem-lista") return;
        ListaAssinadaDeTeste lista = _cenario.ListaDe(chamada);
        if (caso is "dados-mudaram" or "analise-pendente") _cenario.Chamadas.Origem.Resumo = "dados-que-mudaram";
        if (caso == "sem-assinado") _cenario.ArquivosDasListas.Remove(lista.Assinado);
        if (caso == "apagado") _cenario.ArquivosDasListas.Remove(lista.Planilha);
        if (caso == "analise-pendente") _cenario.ConvocarNaBanca(chamada);
    }

    private PublicarResultadoPreliminarDaChamadaCommand Estragar(
        string caso, ChamadaPublicadaView chamada, PublicarResultadoPreliminarDaChamadaCommand pedido)
    {
        DocumentoDoResultado documento = _cenario.ListaDe(chamada).Documento;
        if (caso == "dados-mudaram") _cenario.Chamadas.Origem.Resumo = "dados-que-mudaram";
        if (caso == "origem-mudou") _cenario.Chamadas.Origem.Atual = false;
        if (caso == "substituida") documento.EncerrarPorNovaEmissao(_cenario.Chamadas.Agora).Should().BeTrue();
        if (caso == "em-geracao") return Registrada(chamada, pedido, Pedida(chamada));
        return caso != "outra-chamada" ? pedido : pedido with
        {
            DocumentoDoResultadoId = _cenario.ListaDe(chamada with { ChamadaId = Guid.CreateVersion7(), Numero = 2 }).Documento.Id,
        };
    }

    private PublicarResultadoPreliminarDaChamadaCommand ComDozePartes(
        ChamadaPublicadaView chamada, PublicarResultadoPreliminarDaChamadaCommand pedido)
    {
        DocumentoDoResultado documento = Pedida(chamada);
        ArquivoGerado[] arquivos = [.. Enumerable.Range(1, 12).SelectMany(parte => new[]
        {
            Parte(parte, "pdf", FormatoDeDocumento.Pdf), Parte(parte, "ods", FormatoDeDocumento.Ods),
        })];
        documento.Concluir(arquivos, _cenario.Chamadas.Agora).Should().BeTrue();
        ArquivoAssinadoDoAto[] pares = [.. documento.Arquivos.Where(static a => a.Formato == FormatoDeDocumento.Pdf).Select(Assinada)];
        return Registrada(chamada, pedido, documento) with { ArquivosAssinados = pares };
    }

    private ArquivoGerado Parte(int parte, string extensao, FormatoDeDocumento formato)
    {
        DocumentoAPublicar gravado = DocumentoAPublicar.IniciarGerado(
            _cenario.ProcessoId, $"lista-{parte}.{extensao}", formato, _cenario.Chamadas.Agora.AddHours(1));
        gravado.RegistrarGerado(100, new string('d', 64), _cenario.Chamadas.Agora);
        _cenario.ArquivosDasListas.Add(gravado);
        return new(AnexoDoResultado.ResultadoDaHabilitacao, parte, 12, gravado, [Guid.CreateVersion7()]);
    }

    private ArquivoAssinadoDoAto Assinada(ArquivoDoResultado arquivo)
    {
        DocumentoAPublicar assinado = ListaAssinadaDeTeste.Assinar(
            _cenario.ArquivosDasListas.Single(a => a.Id == arquivo.DocumentoAPublicarId), _cenario.Chamadas.Agora);
        _cenario.ArquivosDasListas.Add(assinado);
        return new(arquivo.Id, assinado.Id);
    }

    private DocumentoDoResultado Pedida(ChamadaPublicadaView chamada) => DocumentoDoResultado.Pedir(
        OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, Item(), 1), new ChamadaDeOrigem(chamada.ChamadaId), chamada.VersaoConfiguracaoId,
        ResumoDoDocumento.ComAssinantes(_cenario.Chamadas.Origem.Resumo, Assinantes().Aptos),
        new("conta-ficticia", "Pessoa fictícia", _cenario.Chamadas.Agora), _cenario.Chamadas.Agora.AddHours(1), Assinantes());

    private PublicarResultadoPreliminarDaChamadaCommand Registrada(
        ChamadaPublicadaView chamada, PublicarResultadoPreliminarDaChamadaCommand pedido, DocumentoDoResultado documento)
    {
        _cenario.Chamadas.Documentos.ObterDaChamadaAsync(_cenario.ProcessoId, chamada.ChamadaId, Item(), documento.Id, Arg.Any<CancellationToken>())
            .Returns(documento);
        return pedido with { DocumentoDoResultadoId = documento.Id };
    }

    private static AssinantesDaEmissao Assinantes() =>
        AssinantesDaEmissao.Criar([new AssinanteApto(1, "conta-ficticia", "Pessoa fictícia")]);

    private string Item() => IdentidadeDoItemDoEdital.DaFase(
        _cenario.Habilitacao, _cenario.Habilitacao.Produtos.Single(p => p.Id == _cenario.ProdutoId)).Chave;

    private ChamadaPublicadaView ChamadaConcluida()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());
        _cenario.ConvocarComParecer(chamada);
        return chamada;
    }

    private void NadaFoiGravado()
    {
        _cenario.AtosGravados.Should().BeEmpty();
        _cenario.PrazosGravados.Should().BeEmpty();
        _cenario.ResultadosGravados.Should().BeEmpty();
        _cenario.AtosNoRegistroCentral.Should().BeEmpty();
    }

    private static IEnumerable<(string?, string)> Resumo(IReadOnlyList<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));
}

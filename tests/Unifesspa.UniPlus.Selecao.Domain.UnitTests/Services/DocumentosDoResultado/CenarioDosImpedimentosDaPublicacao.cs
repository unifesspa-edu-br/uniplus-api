namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O processo de <see cref="CenarioDoDocumentoDaClassificacao"/> visto pela consulta do que impede publicar e, para comparar, pela
/// conferência do cálculo na publicação. Começa sem documento pedido, e quem consulta não tem nenhuma das duas permissões dos arquivos.
/// </summary>
internal sealed class CenarioDosImpedimentosDaPublicacao(PapelDaPublicacaoPrevista papel = PapelDaPublicacaoPrevista.Preliminar)
{
    private static readonly Guid Processo = ApoioDoCalculoDaClassificacao.Processo;

    private readonly UmaTransacaoSemBanco _transacao = new();
    private readonly HashSet<string> _concedidas = [];
    private readonly IDocumentoAPublicarRepository _arquivos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly List<DocumentoAPublicar> _gerados = [];

    internal CenarioDoDocumentoDaClassificacao Classificacao { get; } = new(papel);

    internal CenarioDoCalculoNaPublicacao Publicacao => Classificacao.Publicacao;

    internal void Conceder(params PermissaoSelecao[] permissoes) => _concedidas.UnionWith(permissoes.Select(static permissao => permissao.Codigo));

    /// <summary>Pede o documento com os dados de agora e o deixa na situação dada; é o último do ciclo.</summary>
    internal async Task<DocumentoDoResultado> ComDocumentoAsync(SituacaoDoDocumentoDoResultado situacao)
    {
        PedidoConferido pedido = await Classificacao.ConferidoAsync();
        AssinantesDaEmissao assinantes = CadastroDeAssinantesDeTeste.AsDuasAptas();
        DateTimeOffset pedidoEm = CenarioDoCalculoNaPublicacao.Encerradas;
        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(pedido.Item, pedido.Origem, pedido.VersaoConfiguracaoId,
            ResumoDoDocumento.ComAssinantes(pedido.ResumoSemAssinantes, assinantes.Aptos), new("conta-ficticia", "Servidora de Teste", pedidoEm),
            pedidoEm.AddHours(1), assinantes);
        if (!Terminar(documento, situacao)) throw new InvalidOperationException($"O documento não chegou à situação {situacao}.");
        Classificacao.Documentos.ObterUltimoDeCalculoNoCicloAsync(Classificacao.Item, Arg.Any<CancellationToken>()).Returns(documento);
        Classificacao.Documentos.ObterVigenteDaListaComArquivosAsync(Arg.Any<OrigemDoDocumento>(), Classificacao.Item,
            Arg.Any<CancellationToken>()).Returns(documento);
        Classificacao.Documentos.ObterDeCalculoDoItemAsync(Processo, Classificacao.Item.ItemDoEdital, documento.Id,
            Arg.Any<CancellationToken>()).Returns(documento);
        return documento;
    }

    private bool Terminar(DocumentoDoResultado documento, SituacaoDoDocumentoDoResultado situacao) => situacao switch
    {
        SituacaoDoDocumentoDoResultado.Pronto => Concluir(documento),
        SituacaoDoDocumentoDoResultado.Falhou => documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel),
        SituacaoDoDocumentoDoResultado.Descartado => documento.Descartar(),
        SituacaoDoDocumentoDoResultado.Substituido => Concluir(documento) && documento.EncerrarPorNovaEmissao(documento.PedidoEm.AddMinutes(2)),
        _ => true,
    };

    private bool Concluir(DocumentoDoResultado documento) => documento.Concluir(
        [Arquivo(AnexoDoResultado.Classificacao), Arquivo(AnexoDoResultado.ListaDeEspera), Planilha(AnexoDoResultado.Classificacao), Planilha(AnexoDoResultado.ListaDeEspera)],
        documento.PedidoEm.AddMinutes(1));

    private ArquivoGerado Arquivo(AnexoDoResultado anexo)
    {
        DocumentoAPublicar gerado = ApoioDoDocumentoDoResultado.Gravado(Processo);
        _gerados.Add(gerado);
        return ApoioDoDocumentoDoResultado.Arquivo(anexo, documento: gerado);
    }

    internal (Guid ArquivoId, Guid AssinadoId)[] Assinar(DocumentoDoResultado documento, int quantidade)
    {
        FakeTimeProvider relogio = new(Publicacao.Instante);
        DocumentoAPublicar[] assinados = [.. _gerados.Take(quantidade).Select(gerado => Assinado(gerado, relogio))];
        _arquivos.ListarAssinadosDosArquivosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(assinados);
        _arquivos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_gerados);
        return [.. documento.Arquivos.Where(arquivo => assinados.Any(assinado => assinado.ArquivoGeradoId == arquivo.DocumentoAPublicarId))
            .Select(arquivo => (arquivo.Id, assinados.Single(assinado => assinado.ArquivoGeradoId == arquivo.DocumentoAPublicarId).Id))];
    }

    private static DocumentoAPublicar Assinado(DocumentoAPublicar gerado, FakeTimeProvider relogio)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, relogio, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("\"ficticio\"").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, new string('e', 64), relogio.GetUtcNow(), assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        return assinado;
    }

    internal async Task<string?> CodigoDaListaAsync(DocumentoDoResultado? documento, (Guid ArquivoId, Guid AssinadoId)[] pares)
    {
        _arquivos.ListarDoProcessoAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_gerados);
        ConferenciaDoDocumentoNaPublicacao conferencia = new(new(_transacao, new(Classificacao.Origem(), Classificacao.Origem())), _arquivos);
        ConferenciaDaListaDoResultado lista = new(Classificacao.Documentos, conferencia, new(_arquivos));
        PublicarProdutoDoEditalCommand comando = new(Processo, Publicacao.ProdutoId, null, null, null, null,
            DocumentoDoResultadoId: documento?.Id, ArquivosAssinados: [.. pares.Select(static par => new ArquivoAssinadoDoAto(par.ArquivoId, par.AssinadoId))]);
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(Publicacao.Instante, new DateOnly(2027, 1, 20)));
        PedidoDoAtoConferido pedido = new(comando, PedidoDoAtoDoProcesso.De(comando, []), estado, [], ResultadoDosDocumentos.NaoLido);
        ListaDoResultadoConferida resposta = await lista.ConferirAsync(comando, pedido, new([], new(Classificacao.Calculo.Id, Classificacao.Item)), CancellationToken.None);
        return resposta.Recusas.SingleOrDefault()?.Error.Code;
    }

    internal async Task<string?> CodigoDaConsultaAsync()
    {
        ObterImpedimentosDaPublicacaoQuery query = new(Processo,
            new(Publicacao.ProdutoId, Classificacao.Versao.Id, new(Classificacao.FaseId, UnidadesDeTeste.Ceps.OrigemId)));
        Result<ImpedimentosDaPublicacaoDoResultadoDto> resposta = await Consulta().ObterAsync(query, false, Publicacao.Instante, CancellationToken.None);
        return resposta.Value!.ImpedimentosDaPrimeiraPublicacao!.SingleOrDefault()?.Codigo;
    }

    private ArquivoGerado Planilha(AnexoDoResultado anexo)
    {
        DocumentoAPublicar gerado = ApoioDoDocumentoDoResultado.Gravado(Processo, FormatoDeDocumento.Ods);
        _gerados.Add(gerado);
        return ApoioDoDocumentoDoResultado.Planilha(anexo, gerado);
    }

    /// <summary>A consulta inteira, como a rota a chama depois de autorizar o item.</summary>
    internal Task<Result<ImpedimentosDaPublicacaoDoResultadoDto>> ConsultarAsync(Guid? versaoAutorizada = null, DateTimeOffset? instante = null) =>
        ObterImpedimentosDaPublicacaoQueryHandler.Handle(
            new(Processo, new(Publicacao.ProdutoId, versaoAutorizada ?? Classificacao.Versao.Id, new(Classificacao.FaseId, UnidadesDeTeste.Ceps.OrigemId))),
            new AcessoAosArquivosDoResultado(Verificador()), Consulta(), new FakeTimeProvider(instante ?? Publicacao.Instante), CancellationToken.None);

    internal async Task<ImpedimentosDaPublicacaoDoResultadoDto> ConsultadoAsync(DateTimeOffset? instante = null) =>
        (await ConsultarAsync(instante: instante)).Value ?? throw new InvalidOperationException("O teste espera uma consulta sem recusa.");

    private ConsultaDosImpedimentosDaPublicacao Consulta() => new(_transacao, Classificacao.Configuracoes(), Classificacao.Ocorrencias(),
        Classificacao.Publicados(), Classificacao.Documentos, Classificacao.DoCalculo(),
        new(new(_transacao, new(Classificacao.Origem(), Classificacao.Origem())), _arquivos));

    /// <summary>O que a publicação do mesmo item, com os mesmos dados, recusa por causa do cálculo.</summary>
    internal async Task<DomainError[]> RecusasDoCalculoNaPublicacaoAsync()
    {
        PublicarProdutoDoEditalCommand comando = new(
            Processo, Publicacao.ProdutoId, "5/2027", new DateOnly(2027, 1, 20), "Diretora Fictícia", Guid.CreateVersion7());
        EstadoDoPedidoConferido estado = new(null!, new InstanteDoComando(Publicacao.Instante, new DateOnly(2027, 1, 20)));
        CalculoNaPublicacaoConferido conferido = await Publicacao.Conferencia().ConferirAsync(
            new(comando, PedidoDoAtoDoProcesso.De(comando, []), estado, [], ResultadoDosDocumentos.NaoLido),
            new([], [], []) { Declarado = await DeclaradoAsync() }, informaODocumento: false, CancellationToken.None);
        return [.. conferido.Recusas.Select(static recusa => recusa.Error)];
    }

    private async Task<ItemDeclaradoPelaVersaoVigente> DeclaradoAsync()
    {
        ConfiguracaoVigente vigente = (await Classificacao.Configuracoes()
            .LerDaVersaoAsync(Processo, Classificacao.Versao.Id, CancellationToken.None)).Value!;
        return new(vigente, ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, Publicacao.ProdutoId)!,
            new(CadeiasDosProdutosPrevistos.De([]), []));
    }

    private IVerificadorDeAcesso Verificador()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            if (_transacao.Aberta) throw new InvalidOperationException("A permissão tem de ser decidida antes de abrir a transação da leitura.");
            return _concedidas.Contains(chamada.ArgAt<PermissionRequirement>(0).Permissao) ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado;
        });
        return verificador;
    }

    // Como a leitura real, não admite uma transação dentro de outra.
    private sealed class UmaTransacaoSemBanco : ILeituraNoMesmoInstante
    {
        internal bool Aberta { get; private set; }

        public async Task<T> LerAsync<T>(Func<CancellationToken, Task<T>> leitura, CancellationToken cancellationToken)
        {
            if (Aberta) throw new InvalidOperationException("Já há uma transação aberta.");
            Aberta = true;
            try
            {
                return await leitura(cancellationToken);
            }
            finally
            {
                Aberta = false;
            }
        }
    }
}

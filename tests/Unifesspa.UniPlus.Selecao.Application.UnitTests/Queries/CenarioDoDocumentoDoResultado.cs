namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um documento do resultado, ainda em geração, do único item que divulga o resultado num edital publicado, que tem também outro item.</summary>
internal sealed class CenarioDoDocumentoDoResultado
{
    internal static readonly DateTimeOffset PedidoEm = CenarioDosProdutosPrevistos.Agora;
    internal static readonly DateTimeOffset PrazoAte = PedidoEm.AddHours(1);

    private readonly CenarioDosProdutosPrevistos _publicado = new();
    private readonly ProdutoDaFase _resultado = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _outro = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
    private readonly IDocumentoAPublicarRepository _arquivos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly List<DocumentoAPublicar> _gravados = [];
    private Guid _versaoId;
    private FaseCronograma _fase = null!;

    internal IDocumentosDoResultadoRepository Documentos { get; } = Substitute.For<IDocumentosDoResultadoRepository>();
    internal ILeitorDosCalculosDaClassificacao Calculos { get; } = Substitute.For<ILeitorDosCalculosDaClassificacao>();
    internal FakeTimeProvider Relogio { get; } = new(PedidoEm);
    internal IPublicacoesDoCalculoRepository Publicacoes { get; } = Substitute.For<IPublicacoesDoCalculoRepository>();
    internal IDocumentoAPublicarRepository Arquivos => _arquivos;
    internal IProcessoSeletivoRepository Processos => _publicado.Processos;
    internal OrigemDeTeste Origem { get; } = new([]);
    internal IAtoDoProcessoRepository Atos => _publicado.Atos;
    internal IReadOnlyList<DocumentoAPublicar> ArquivosGerados => _gravados;
    internal DocumentoDoResultado Documento { get; private set; } = null!;
    internal Guid ProcessoId => _publicado.ProcessoId;

    /// <summary>A fase do item e a unidade responsável por ela.</summary>
    internal UnidadeDaFase Fase { get; } = new(Guid.CreateVersion7(), UnidadesDeTeste.Cga.OrigemId);

    internal Guid CalculoId { get; } = Guid.CreateVersion7();
    internal ItemDaClassificacao Item => new(_resultado.Id, _versaoId, Fase);
    internal ItemDaClassificacao OutroItem => new(_outro.Id, _versaoId, Fase);

    internal static async Task<CenarioDoDocumentoDoResultado> CriarAsync(bool comNome = false)
    {
        CenarioDoDocumentoDoResultado cenario = new();
        CenarioDosProdutosPrevistos publicado = cenario._publicado;
        ConfiguracaoDivulgacao? divulgacao = comNome
            ? ConfiguracaoDivulgacao.Criar([ConfiguracaoDivulgacao.NumeroInscricao, ConfiguracaoDivulgacao.Nome], "Justificativa da divulgação").Value
            : null;
        cenario._fase = CenarioDosProdutosPrevistos.Fase("RESULTADO", 1, cenario._resultado, cenario._outro);
        publicado.Cronograma([cenario._fase], divulgacao: divulgacao);
        VersaoConfiguracao versao = (await publicado.Processos.ObterVersaoVigenteAsync(publicado.ProcessoId, PedidoEm, CancellationToken.None))!;
        publicado.Processos.ObterVersaoDoProcessoAsync(publicado.ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        cenario._versaoId = versao.Id;
        cenario.Pedir(publicado.ItensDoCronograma[cenario._resultado.Id].Chave);
        cenario.Calculos.ObterVersaoDaConfiguracaoAsync(publicado.ProcessoId, cenario.Documento.ItemDoEdital, cenario.CalculoId, Arg.Any<CancellationToken>())
            .Returns(versao.Id);
        cenario._arquivos.ListarDoProcessoAsync(publicado.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => cenario._gravados.Where(gravado => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(gravado.Id)).ToArray());
        return cenario;
    }

    internal void RetificarSemNome()
    {
        _publicado.Cronograma([_fase]);
        _versaoId = _publicado.VersaoPublicadaId;
    }

    /// <summary>A conta que consulta os dados identificadores e os sensíveis na unidade responsável pela fase.</summary>
    internal DecisoesDeAcessoDeTeste ContaComAsDuas() =>
        new DecisoesDeAcessoDeTeste("conta-ficticia", PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar)
            .NaUnidade(PermissaoSelecao.DadosIdentificadoresConsultar, Fase.UnidadeId)
            .NaUnidade(PermissaoSelecao.DadosSensiveisConsultar, Fase.UnidadeId);

    internal ConsultaDoDocumentoDoResultado Consulta(DecisoesDeAcessoDeTeste? conta = null) =>
        new(new ConfiguracaoVigenteDoProcesso(_publicado.Processos, _publicado.Codecs), Documentos, _arquivos,
            new((conta ?? ContaComAsDuas()).Verificador), Relogio, Disponibilidade(), Calculos);

    internal DisponibilidadeDosArquivosDoResultado Disponibilidade() => new(Atos, _arquivos);

    internal DocumentoDoItemQueRecebeAssinatura DoItem() => new(Consulta(), _arquivos,
        new ConfiguracaoVigenteDoProcesso(_publicado.Processos, _publicado.Codecs),
        new LeituraDoResultadoPublicado(
            new LeituraDosCiclosDosItens(_publicado.Atos, new DeclaracoesDeCicloNovoDasVersoes(_publicado.Processos, _publicado.Codecs)),
            Publicacoes),
        Relogio, new(new(Substitute.For<ILeituraNoMesmoInstante>(), new(Origem, Origem)), _arquivos));

    /// <summary>Publica o resultado do item ligado ao cálculo do documento.</summary>
    internal void PublicarOResultado()
    {
        AtoDoProcesso ato = _publicado.Publicar(CenarioDosProdutosPrevistos.Materia, _resultado.Id);
        PublicacaoDoCalculo publicacao = PublicacaoDoCalculo.Registrar(
            ato, CalculoId, OcorrenciaDoItemDoEdital.Criar(ProcessoId, ato.ItemDoEdital!, ato.CicloDoItem!.Value));
        Publicacoes.ObterDoAtoAsync(ato.Id, Arg.Any<CancellationToken>()).Returns(publicacao);
    }

    /// <summary>Publica o resultado sem vínculo com cálculo.</summary>
    internal void PublicarOResultadoSemCalculo() => _publicado.Publicar(CenarioDosProdutosPrevistos.Materia, _resultado.Id);

    /// <summary>
    /// Termina a geração com a planilha de cada anexo, uma parte em PDF da lista de espera e duas da classificação, a segunda com as
    /// inscrições dadas.
    /// </summary>
    internal void Concluir(params Guid[] inscricoesDaSegundaParte)
    {
        Guid daPrimeiraParte = Guid.CreateVersion7();
        Documento.Concluir(
        [
            new(AnexoDoResultado.ListaDeEspera, 1, 1, Gravado("anexo-ii.ods", 350, FormatoDeDocumento.Ods), []),
            new(AnexoDoResultado.ListaDeEspera, 1, 1, Gravado("anexo-ii.pdf", 300), []),
            new(AnexoDoResultado.Classificacao, 1, 1, Gravado("anexo-i.ods", 250, FormatoDeDocumento.Ods), [daPrimeiraParte, .. inscricoesDaSegundaParte]),
            new(AnexoDoResultado.Classificacao, 2, 2, Gravado("anexo-i-parte-2.pdf", 200), inscricoesDaSegundaParte),
            new(AnexoDoResultado.Classificacao, 1, 2, Gravado("anexo-i-parte-1.pdf", 100), [daPrimeiraParte]),
        ], PedidoEm.AddMinutes(2));
    }

    // A segunda pessoa da lista não podia assinar no momento do pedido.
    private static AssinantesDaEmissao Assinantes { get; } = AssinantesDaEmissao.Criar(
    [
        new AssinanteApto(1, "conta-ficticia-a", "Betina Fictícia"), new AssinantePulado(2, CausaDoAssinantePulado.Inativo),
        new AssinanteApto(3, "conta-ficticia-c", "Breno Fictício"),
    ]);

    private void Pedir(string itemDoEdital)
    {
        Documento = DocumentoDoResultado.Pedir(OcorrenciaDoItemDoEdital.Criar(ProcessoId, itemDoEdital, 1), new CalculoDeOrigem(CalculoId),
            _versaoId, ResumoDoDocumento.ComAssinantes(Origem.Resumo, Assinantes.Aptos),
            new("conta-ficticia", "Servidora Fictícia", PedidoEm), PrazoAte, Assinantes);
        Documentos.ObterDeCalculoDoItemAsync(ProcessoId, itemDoEdital, Documento.Id, Arg.Any<CancellationToken>()).Returns(Documento);
    }

    private DocumentoAPublicar Gravado(string nome, long tamanho, FormatoDeDocumento formato = FormatoDeDocumento.Pdf)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(ProcessoId, nome, formato, PrazoAte);
        documento.RegistrarGerado(tamanho, new string('d', 64), PedidoEm.AddMinutes(1));
        _gravados.Add(documento);
        return documento;
    }
}

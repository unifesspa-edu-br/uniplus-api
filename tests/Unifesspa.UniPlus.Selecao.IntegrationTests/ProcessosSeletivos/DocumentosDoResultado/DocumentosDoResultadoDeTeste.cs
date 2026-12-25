namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Os pedidos de documento do resultado de um cálculo e os arquivos que o sistema geraria, sempre com dados fictícios.</summary>
internal static class DocumentosDoResultadoDeTeste
{
    internal static readonly DateTimeOffset PedidoEm = CenarioDeDesignacaoParaAutorizacao.Inicio;
    internal static readonly DateTimeOffset GeradoEm = PedidoEm.AddMinutes(2);

    private static readonly DateTimeOffset PrazoAte = PedidoEm.AddMinutes(10);

    /// <summary>A lista da fase, em que a primeira pessoa ficou de fora.</summary>
    internal static readonly AssinantesDaEmissao Assinantes = AssinantesDaEmissao.Criar(
    [
        new AssinantePulado(1, CausaDoAssinantePulado.Inativo), new AssinanteApto(2, "conta-ficticia-de-breno", "Breno Fictício de Souza"),
    ]);

    /// <param name="digito">O dígito hexadecimal repetido no resumo dos dados.</param>
    /// <param name="depois">Quanto tempo depois de <see cref="PedidoEm"/> o documento é pedido.</param>
    internal static DocumentoDoResultado Pedir(CalculoDaClassificacao calculo, char digito, TimeSpan depois = default) => DocumentoDoResultado.Pedir(
        ItemDe(calculo), new CalculoDeOrigem(calculo.Id), calculo.VersaoConfiguracaoId, new string(digito, 64),
        new("conta-ficticia", "Servidora de Teste", PedidoEm + depois), PrazoAte + depois, Assinantes);

    internal static OcorrenciaDoItemDoEdital ItemDe(CalculoDaClassificacao calculo) =>
        OcorrenciaDoItemDoEdital.Criar(calculo.ProcessoSeletivoId, calculo.ItemDoEdital, calculo.CicloDoItem);

    /// <summary>Grava o cálculo concluído de seis pessoas, com o número dado.</summary>
    internal static async Task<CalculoDaClassificacao> CalcularAsync(
        CenarioDoCalculoDaClassificacao cenario, UniPlusDbContext contexto, Guid[] pessoas, int numero = 1)
    {
        CalculoDaClassificacao calculo = cenario.Registrar(ResultadosDaClassificacaoDeTeste.Concluida(pessoas), numero);
        new CalculosDaClassificacaoRepository(contexto).Adicionar(calculo);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return calculo;
    }

    /// <summary>O registro de um PDF que o sistema já gravou.</summary>
    internal static DocumentoAPublicar Gravado(Guid processoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarGerado(processoId, "Resultado preliminar – Anexo I", FormatoDeDocumento.Pdf, PrazoAte);
        documento.RegistrarGerado(2048, new string('a', 64), GeradoEm);
        return documento;
    }

    /// <summary>Grava um documento na situação indicada; o pronto tem um arquivo com as inscrições dadas.</summary>
    internal static async Task<DocumentoDoResultado> GravarAsync(
        UniPlusDbContext contexto, CalculoDaClassificacao calculo, char digito, SituacaoDoDocumentoDoResultado situacao, params Guid[] inscricoes)
    {
        DocumentoDoResultado documento = Pedir(calculo, digito);
        Terminar(contexto, documento, situacao, inscricoes).Should().BeTrue();
        contexto.Add(documento);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        return documento;
    }

    private static bool Terminar(UniPlusDbContext contexto, DocumentoDoResultado documento, SituacaoDoDocumentoDoResultado situacao, Guid[] inscricoes) =>
        situacao switch
        {
            SituacaoDoDocumentoDoResultado.Pronto => Concluir(contexto, documento, inscricoes),
            SituacaoDoDocumentoDoResultado.Falhou => documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel),
            SituacaoDoDocumentoDoResultado.Descartado => documento.Descartar(),
            SituacaoDoDocumentoDoResultado.Substituido => Concluir(contexto, documento, inscricoes) && documento.EncerrarPorNovaEmissao(GeradoEm),
            _ => true,
        };

    /// <summary>Conclui o documento com um arquivo por anexo, acrescentados ao contexto. As inscrições ficam no da classificação.</summary>
    internal static bool Concluir(UniPlusDbContext contexto, DocumentoDoResultado documento, params Guid[] inscricoes)
    {
        DocumentoAPublicar classificacao = Gravado(documento.ProcessoSeletivoId);
        DocumentoAPublicar listaDeEspera = Gravado(documento.ProcessoSeletivoId);
        contexto.AddRange(classificacao, listaDeEspera);
        return documento.Concluir(
            [new(AnexoDoResultado.Classificacao, 1, 1, classificacao, inscricoes), new(AnexoDoResultado.ListaDeEspera, 1, 1, listaDeEspera, [])], GeradoEm);
    }
}

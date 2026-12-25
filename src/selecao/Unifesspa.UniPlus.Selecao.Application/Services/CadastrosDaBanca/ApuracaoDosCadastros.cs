namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Avalia, com as respostas dos formulários já enviados, o que depende delas em cadastros de uma mesma versão da configuração: os
/// documentos da etapa e os dados que os itens de conferência citam. Não autoriza nem grava.
/// </summary>
public sealed class ApuracaoDosCadastros(
    ILeitorDasRespostasDasInscricoes respostas, DatasDeReferenciaDasVersoesDivulgadas versoes, IResolvedorFusoInstitucional fuso)
{
    /// <summary>Resolve o contexto uma vez por oferta de curso e conjunto de formulários enviados e lê juntas as respostas de cada conjunto.</summary>
    /// <returns>O que se apurou de cada cadastro, pela avaliação, ou a primeira falha: nenhum cadastro sai incompleto.</returns>
    internal async Task<Result<IReadOnlyDictionary<Guid, DocumentosApurados>>> ApurarAsync(ConfiguracaoVigente versao, DadosQueAEtapaAnalisa daEtapa,
        IReadOnlyList<CadastroLido> cadastros, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DocumentosApurados> apurados = [];
        foreach (CadastroLido[] grupo in cadastros.GroupBy(ChaveDoContexto).Select(static grupo => grupo.ToArray()))
        {
            Result<ContextoDaVersaoFixada> contexto = ContextoDaChamada(versao, grupo[0]);
            DomainError? falha = contexto.IsFailure
                ? contexto.Error
                : await AvaliarAsync(DosDocumentos(new(contexto.Value!, daEtapa)), versao.NumeroDaVersao, grupo, apurados, cancellationToken)
                    .ConfigureAwait(false);
            if (falha is not null) return Result<IReadOnlyDictionary<Guid, DocumentosApurados>>.Failure(falha);
        }
        return Result<IReadOnlyDictionary<Guid, DocumentosApurados>>.Success(apurados);
    }

    /// <returns>Uma entrada para cada dado citado da pessoa candidata, pelas mesmas respostas que os documentos usam.</returns>
    internal async Task<Result<IReadOnlyDictionary<string, DadoResolvido>>> ResolverDadosAsync(ConfiguracaoVigente versao,
        IReadOnlyCollection<string> citados, CadastroLido cadastro, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = ContextoDaChamada(versao, cadastro);
        if (contexto.IsFailure) return Result<IReadOnlyDictionary<string, DadoResolvido>>.Failure(contexto.Error!);
        Dictionary<Guid, IReadOnlyDictionary<string, DadoResolvido>> resolvidos = [];
        DomainError? falha = await AvaliarAsync(DosDados(new(contexto.Value!, new(citados, [], []))), versao.NumeroDaVersao, [cadastro], resolvidos,
            cancellationToken).ConfigureAwait(false);
        return falha is null
            ? Result<IReadOnlyDictionary<string, DadoResolvido>>.Success(resolvidos[cadastro.Pedido.AvaliacaoId])
            : Result<IReadOnlyDictionary<string, DadoResolvido>>.Failure(falha);
    }

    /// <summary>
    /// O contexto da versão que a chamada segue, para a oferta de curso da convocação e os formulários enviados cujas respostas a etapa usa.
    /// </summary>
    private static Result<ContextoDaVersaoFixada> ContextoDaChamada(ConfiguracaoVigente versao, CadastroLido cadastro) =>
        ContextoDaVersaoFixadaResolver.ParaAsOpcoes(versao.Lida, cadastro.OfertaCursoId, null,
            [.. versao.Configuracao.Coleta.Formularios.Where(formulario => cadastro.Envios.FormulariosRespondidos.Contains(formulario.Codigo.Valor))]);

    private static (Guid, string) ChaveDoContexto(CadastroLido cadastro) => (cadastro.OfertaCursoId,
        string.Join('|', cadastro.Envios.FormulariosRespondidos.Order(StringComparer.Ordinal)));

    private static AvaliacaoDosCadastros<DocumentosApurados> DosDocumentos(DocumentosNaVersaoDaChamada documentos) =>
        new(documentos.CalculaDadoDeData, documentos.Pedidas, documentos.Avaliar);

    private static AvaliacaoDosCadastros<IReadOnlyDictionary<string, DadoResolvido>> DosDados(DadosCitadosNaVersaoFixada dados) =>
        new(dados.CalculaDadoDeData, dados.Pedidas, (_, lida, envio, datas, daConvocacao) => Result<IReadOnlyDictionary<string, DadoResolvido>>.Success(
            dados.Resolver(lida, envio, datas, daConvocacao).Dados));

    private async Task<DomainError?> AvaliarAsync<TApurado>(AvaliacaoDosCadastros<TApurado> avaliacao, int numeroDaVersao, CadastroLido[] grupo,
        Dictionary<Guid, TApurado> apurados, CancellationToken cancellationToken)
    {
        Result<TimeZoneInfo> zona = fuso.Resolver();
        if (zona.IsFailure) return zona.Error;
        DatasIntroduzidasPelasVersoes? datas = avaliacao.CalculaDadoDeData
            ? await versoes.LerAsync(grupo[0].Encaminhamento.ProcessoSeletivoId, numeroDaVersao, cancellationToken).ConfigureAwait(false) : null;
        IReadOnlyDictionary<Guid, RespostasLidas> lidas = await respostas.LerDosEnviosAsync(
            [.. grupo.Select(static cadastro => new RespostasDeEnvios(cadastro.Pedido.AvaliacaoId, cadastro.Inscricao.Id, cadastro.Envios.ComAsRespostas))],
            avaliacao.Pedidas, cancellationToken).ConfigureAwait(false);
        foreach (CadastroLido cadastro in grupo)
        {
            Result<TApurado> apurado = Avaliar(avaliacao, cadastro, lidas[cadastro.Pedido.AvaliacaoId], (zona.Value!, datas));
            if (apurado.IsFailure) return apurado.Error;
            apurados[cadastro.Pedido.AvaliacaoId] = apurado.Value!;
        }
        return null;
    }

    private static Result<TApurado> Avaliar<TApurado>(AvaliacaoDosCadastros<TApurado> avaliacao, CadastroLido cadastro,
        RespostasLidas lida, (TimeZoneInfo Zona, DatasIntroduzidasPelasVersoes? Datas) referencias)
    {
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = referencias.Datas?.ParaAInscricaoFixadaEm(cadastro.Inscricao.VersaoFormularioId)
            ?? Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([]);
        return datas.IsFailure
            ? Result<TApurado>.Failure(datas.Error!)
            : avaliacao.Avaliar(cadastro, lida, Envio(cadastro, referencias.Zona), datas.Value!, DadosDaConvocacao(cadastro, lida, referencias.Zona));
    }

    // O que se sabe da pessoa só pela convocação: a modalidade em que foi convocada e a idade no primeiro envio feito para ela.
    private static Dictionary<string, DadoResolvido> DadosDaConvocacao(CadastroLido cadastro, RespostasLidas lida, TimeZoneInfo zona) =>
        new(ModalidadeDoCandidato.SoAModalidade(cadastro.Encaminhamento.ModalidadeDeOrigemCodigo), StringComparer.Ordinal)
        {
            [IdadeNoEnvioDaHabilitacao.Dado] = IdadeNoEnvioDaHabilitacao.Calcular(lida.Formulario.Preenchimento.Respostas,
                cadastro.Envios.PrimeiroEnvio is { } instante ? new(instante, zona) : null),
        };

    private static EnvioDasRespostas? Envio(CadastroLido cadastro, TimeZoneInfo zona) =>
        (cadastro.Envios.RespondidoEm ?? cadastro.Inscricao.EnviadaEm) is { } instante ? new(instante, zona) : null;

    /// <summary>O que se avalia num cadastro com as respostas lidas dele, e o que é preciso ler para isso.</summary>
    private sealed record AvaliacaoDosCadastros<TApurado>(bool CalculaDadoDeData, RespostasPedidas Pedidas,
        Func<CadastroLido, RespostasLidas, EnvioDasRespostas?, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>,
            IReadOnlyDictionary<string, DadoResolvido>, Result<TApurado>> Avaliar);
}

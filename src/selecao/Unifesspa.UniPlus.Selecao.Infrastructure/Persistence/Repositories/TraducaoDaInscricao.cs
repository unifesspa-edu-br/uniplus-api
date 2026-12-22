namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// A tradução da inscrição nos dois sentidos, num lugar só: das linhas gravadas para o <see cref="Inscricao"/> e do
/// <see cref="Inscricao"/> para as linhas e o registro que o EF Core grava. Cifra e decifra por <see cref="ValorGravadoDaResposta"/>,
/// na fronteira do repositório (ADR-0121); nada disso acontece num <c>ValueConverter</c> síncrono.
/// </summary>
internal sealed class TraducaoDaInscricao
{
    private readonly ValorGravadoDaResposta _valores;

    public TraducaoDaInscricao(ValorGravadoDaResposta valores)
    {
        ArgumentNullException.ThrowIfNull(valores);

        _valores = valores;
    }

    public async Task<Inscricao> InscricaoAsync(InscricaoRecord record, LinhasDaInscricao linhas, CancellationToken cancellationToken)
    {
        RespostasLidasDaInscricao lidas = await LerRespostasAsync(linhas, cancellationToken).ConfigureAwait(false);
        Cpf cpf = CpfDaInscricao.Lido(record.Id, lidas.Informadas);

        return Inscricao.Reidratar(record.Id, record.ProcessoSeletivoId,
            TitularDaInscricao.Reidratar(cpf, record.ContaId, record.EmissorToken),
            Estado(record),
            Formulario(record, linhas, lidas), record.Revisao, new DatasDeGravacaoDaInscricao(record.CreatedAt, record.UpdatedAt));
    }

    /// <summary>O formulário da inscrição com as linhas lidas, que podem ser só parte das gravadas: o que não foi lido não aparece.</summary>
    public async Task<FormularioDaInscricao> FormularioAsync(InscricaoRecord record, LinhasDaInscricao linhas, CancellationToken cancellationToken) =>
        Formulario(record, linhas, await LerRespostasAsync(linhas, cancellationToken).ConfigureAwait(false));

    private static FormularioDaInscricao Formulario(InscricaoRecord record, LinhasDaInscricao linhas, RespostasLidasDaInscricao lidas) =>
        FormularioDaInscricao.Reidratar(record.VersaoFormularioId,
            PreenchimentoDoCandidato.Criar(Opcoes(record), lidas.Informadas, lidas.Grupos(), AceitesDoPreenchimento.Ler(linhas)),
            lidas.Derivadas, lidas.Definicoes, PreenchimentosDaInscricao.Ler(linhas), lidas.DatasDeReferencia);

    internal static EstadoDaInscricao Estado(InscricaoRecord record) =>
        EstadoDaInscricao.Reidratar(record.Situacao, record.NumeroInscricao, CancelamentoDaInscricao.Reidratar(record.CanceladaEm, record.CanceladaPor, record.MotivoDoCancelamento));

    internal static OpcoesDeCursoDaInscricao Opcoes(InscricaoRecord record) =>
        OpcoesDeCursoDaInscricao.Reidratar(record.OfertaCursoId, record.OfertaCursoSegundaOpcaoId, record.OfertaCursoListaDeEsperaId);

    /// <summary>
    /// As linhas que o conteúdo deve ter. Cifra antes de qualquer mutação do que o ChangeTracker
    /// rastreia: se a cifragem falhar, nada fica pela metade para um <c>SaveChangesAsync</c> gravar.
    /// </summary>
    public async Task<LinhasDaInscricao> LinhasAsync(ConteudoParaGravar conteudo, IReadOnlyList<PreenchimentoDoFormularioRecord> preenchimentos, CancellationToken cancellationToken)
    {
        LinhasDaInscricao linhas = LinhasDaInscricao.Vazias;
        linhas.Preenchimentos.AddRange(preenchimentos);

        await AcrescentarRespostasAsync(linhas, conteudo, conteudo.Formulario.Preenchimento.Respostas, null, OrigemDaResposta.Informada, cancellationToken).ConfigureAwait(false);
        await AcrescentarRespostasAsync(linhas, conteudo, conteudo.Formulario.Derivados, null, OrigemDaResposta.Calculada, cancellationToken).ConfigureAwait(false);
        await AcrescentarOcorrenciasAsync(linhas, conteudo, cancellationToken).ConfigureAwait(false);
        linhas.Aceites.AddRange(AceitesDoPreenchimento.Gravar(conteudo, linhas.Preenchimentos));
        PreenchimentosDaInscricao.Atribuir(conteudo, linhas);

        return linhas;
    }

    /// <summary>
    /// Não toca <c>CreatedAt</c>/<c>UpdatedAt</c>: quem o EF rastreia é <see cref="InscricaoRecord"/>,
    /// que não herda <c>EntityBase</c> — o carimbo é de quem chama.
    /// </summary>
    public static void PreencherRegistro(InscricaoRecord record, Inscricao entity, byte[] cpfIndice)
    {
        record.ProcessoSeletivoId = entity.ProcessoSeletivoId;
        record.CpfIndice = cpfIndice;
        record.ContaId = entity.Titular.ContaId;
        record.EmissorToken = entity.Titular.EmissorToken;
        record.Situacao = entity.Estado.Situacao;
        record.VersaoFormularioId = entity.Formulario.VersaoFormularioId;
        record.OfertaCursoId = entity.Formulario.Preenchimento.Opcoes.Primeira;
        record.OfertaCursoSegundaOpcaoId = entity.Formulario.Preenchimento.Opcoes.Segunda;
        record.OfertaCursoListaDeEsperaId = entity.Formulario.Preenchimento.Opcoes.ListaDeEspera;
        record.NumeroInscricao = entity.Estado.NumeroInscricao;
        record.CanceladaEm = entity.Estado.Cancelamento?.CanceladaEm;
        record.CanceladaPor = entity.Estado.Cancelamento?.CanceladaPor;
        record.MotivoDoCancelamento = entity.Estado.Cancelamento?.MotivoDoCancelamento;
        record.Revisao = entity.Revisao;
    }

    private async Task<RespostasLidasDaInscricao> LerRespostasAsync(LinhasDaInscricao linhas, CancellationToken cancellationToken)
    {
        RespostasLidasDaInscricao lidas = new(linhas.Ocorrencias);

        foreach (IGrouping<(Guid? OcorrenciaId, string DadoCodigo), RespostaDaInscricaoRecord> dado in linhas.Respostas
            .GroupBy(static r => (r.OcorrenciaId, r.DadoCodigo)))
        {
            await LerDadoAsync(lidas, dado, linhas.Ocorrencias, cancellationToken).ConfigureAwait(false);
        }

        foreach (EnderecoDaInscricaoRecord endereco in linhas.Enderecos)
        {
            lidas.AcrescentarEndereco(endereco);
        }

        return lidas;
    }

    private async Task LerDadoAsync(
        RespostasLidasDaInscricao lidas,
        IGrouping<(Guid? OcorrenciaId, string DadoCodigo), RespostaDaInscricaoRecord> dado,
        IReadOnlyList<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias,
        CancellationToken cancellationToken)
    {
        RespostaDaInscricaoRecord primeira = dado.First();
        if (primeira is { OcorrenciaId: null, Origem: OrigemDaResposta.Calculada, DataDeReferencia: { } data })
            lidas.AcrescentarData(primeira.DadoCodigo, data);
        bool multivalorado = primeira.Posicao is not null;
        List<JsonElement> valores = await LerValoresAsync(dado, ocorrencias, cancellationToken).ConfigureAwait(false);

        lidas.AcrescentarDado(
            dado.Key.OcorrenciaId,
            primeira.Origem,
            dado.Key.DadoCodigo,
            multivalorado ? JsonSerializer.SerializeToElement(valores) : valores[0],
            DefinicaoLida(primeira, multivalorado), primeira.DataDeReferencia);
    }

    private async Task<List<JsonElement>> LerValoresAsync(
        IGrouping<(Guid? OcorrenciaId, string DadoCodigo), RespostaDaInscricaoRecord> dado,
        IReadOnlyList<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias, CancellationToken cancellationToken)
    {
        OcorrenciaDeGrupoDaInscricaoRecord? ocorrencia = ocorrencias.SingleOrDefault(o => o.Id == dado.Key.OcorrenciaId);
        (string Grupo, string Membro)? identidade = ocorrencia is null ? null : (ocorrencia.GrupoCodigo, ocorrencia.MembroId);
        List<JsonElement> valores = [];
        foreach (RespostaDaInscricaoRecord linha in dado.OrderBy(static r => r.Posicao))
        {
            valores.Add(await _valores.LerAsync(linha, cancellationToken, identidade).ConfigureAwait(false));
        }

        return valores;
    }

    private static DefinicaoDaResposta DefinicaoLida(RespostaDaInscricaoRecord primeira, bool multivalorado)
    {
        bool cifrada = primeira.ValorCifrado is not null;
        bool cifraIndividual = cifrada && DefinicaoDaResposta.EhDadoComCifraIndividual(primeira.DadoCodigo);

        return new DefinicaoDaResposta(primeira.Tipo, multivalorado, cifrada && !cifraIndividual, null, cifraIndividual);
    }

    private async Task AcrescentarOcorrenciasAsync(LinhasDaInscricao linhas, ConteudoParaGravar conteudo, CancellationToken cancellationToken)
    {
        int ordem = 0;
        foreach ((string grupoCodigo, IReadOnlyList<OcorrenciaDeGrupoInscricao> ocorrencias) in conteudo.Formulario.Preenchimento.Grupos)
        {
            foreach (OcorrenciaDeGrupoInscricao ocorrencia in ocorrencias)
            {
                await AcrescentarOcorrenciaAsync(linhas, conteudo, grupoCodigo, ocorrencia, ordem++, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task AcrescentarOcorrenciaAsync(
        LinhasDaInscricao linhas,
        ConteudoParaGravar conteudo,
        string grupoCodigo,
        OcorrenciaDeGrupoInscricao ocorrencia,
        int ordem,
        CancellationToken cancellationToken)
    {
        OcorrenciaDeGrupoDaInscricaoRecord registro = new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = conteudo.InscricaoId,
            GrupoCodigo = grupoCodigo,
            MembroId = ocorrencia.Id,
            Ordem = ordem,
        };
        linhas.Ocorrencias.Add(registro);
        await AcrescentarRespostasAsync(linhas, conteudo, ocorrencia.Respostas, registro, OrigemDaResposta.Informada, cancellationToken).ConfigureAwait(false);
        await AcrescentarIdadesAsync(linhas, conteudo, ocorrencia, registro, cancellationToken).ConfigureAwait(false);
    }

    private async Task AcrescentarIdadesAsync(LinhasDaInscricao linhas, ConteudoParaGravar conteudo, OcorrenciaDeGrupoInscricao pessoa,
        OcorrenciaDeGrupoDaInscricaoRecord registro, CancellationToken cancellationToken)
    {
        foreach ((string codigo, RespostaCalculadaComData calculada) in pessoa.Calculadas)
        {
            DefinicaoDaResposta definicao = DefinicaoExigida(conteudo, codigo);
            RespostaDaInscricaoRecord linha = LinhaDaResposta(conteudo.InscricaoId, codigo, definicao, registro.Id, OrigemDaResposta.Calculada, 0);
            linha.DataDeReferencia = calculada.Referencia;
            await GravarValorAsync(linha, calculada.Resposta, definicao, conteudo, registro, cancellationToken).ConfigureAwait(false);
            linhas.Respostas.Add(linha);
        }
    }

    private async Task AcrescentarRespostasAsync(
        LinhasDaInscricao linhas,
        ConteudoParaGravar conteudo,
        IReadOnlyDictionary<string, JsonElement> respostas,
        OcorrenciaDeGrupoDaInscricaoRecord? ocorrencia,
        OrigemDaResposta origem,
        CancellationToken cancellationToken)
    {
        foreach ((string codigo, JsonElement valor) in respostas)
        {
            DefinicaoDaResposta definicao = DefinicaoExigida(conteudo, codigo);
            if (definicao.Tipo == TipoDoValorDeResposta.Endereco)
            {
                linhas.Enderecos.Add(EnderecoGravavel(conteudo, codigo, valor, definicao, ocorrencia?.Id, origem));
                continue;
            }

            linhas.Respostas.AddRange(
                await ValoresGravaveisAsync(conteudo, codigo, valor, definicao, ocorrencia, origem, cancellationToken).ConfigureAwait(false));
        }
    }

    private static DefinicaoDaResposta DefinicaoExigida(ConteudoParaGravar conteudo, string codigo) =>
        conteudo.Formulario.DefinicoesDasRespostas.TryGetValue(codigo, out DefinicaoDaResposta? definicao)
            ? definicao
            : throw new InvalidOperationException($"A inscrição {conteudo.InscricaoId} tem resposta de '{codigo}' sem definição da resposta.");

    private static EnderecoDaInscricaoRecord EnderecoGravavel(
        ConteudoParaGravar conteudo, string codigo, JsonElement valor, DefinicaoDaResposta definicao, Guid? ocorrenciaId, OrigemDaResposta origem)
    {
        if (definicao.Identificador || !EnderecoDeclarado.TentarLer(valor, out EnderecoDeclarado endereco))
        {
            throw new InvalidOperationException($"A resposta de '{codigo}' da inscrição {conteudo.InscricaoId} não é um endereço gravável.");
        }

        return EnderecoGravadoDaInscricao.NaLinha(endereco, conteudo.InscricaoId, ocorrenciaId, codigo, origem);
    }

    private async Task<List<RespostaDaInscricaoRecord>> ValoresGravaveisAsync(
        ConteudoParaGravar conteudo,
        string codigo,
        JsonElement valor,
        DefinicaoDaResposta definicao,
        OcorrenciaDeGrupoDaInscricaoRecord? ocorrencia,
        OrigemDaResposta origem,
        CancellationToken cancellationToken)
    {
        JsonElement[] valores = definicao.Multivalorado ? [.. valor.EnumerateArray()] : [valor];
        List<RespostaDaInscricaoRecord> linhas = [];
        for (int posicao = 0; posicao < valores.Length; posicao++)
        {
            RespostaDaInscricaoRecord linha = LinhaDaResposta(conteudo.InscricaoId, codigo, definicao, ocorrencia?.Id, origem, posicao);
            if (origem == OrigemDaResposta.Calculada && ocorrencia is null
                && conteudo.Formulario.DatasDeReferenciaDosDerivados.TryGetValue(codigo, out DateOnly data)) linha.DataDeReferencia = data;
            await GravarValorAsync(linha, valores[posicao], definicao, conteudo, ocorrencia, cancellationToken).ConfigureAwait(false);
            linhas.Add(linha);
        }

        return linhas;
    }

    private static RespostaDaInscricaoRecord LinhaDaResposta(
        Guid inscricaoId, string codigo, DefinicaoDaResposta definicao, Guid? ocorrenciaId, OrigemDaResposta origem, int posicao) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            OcorrenciaId = ocorrenciaId,
            DadoCodigo = codigo,
            Posicao = definicao.Multivalorado ? posicao : null,
            Origem = origem,
            Tipo = definicao.Tipo,
        };

    private Task GravarValorAsync(
        RespostaDaInscricaoRecord linha, JsonElement valor, DefinicaoDaResposta definicao, ConteudoParaGravar conteudo, OcorrenciaDeGrupoDaInscricaoRecord? ocorrencia, CancellationToken cancellationToken)
    {
        (string Codigo, string? Rotulo)? municipio = definicao.EhMunicipio ? MunicipioGravavel(conteudo, linha.DadoCodigo, valor) : null;

        (string Grupo, string Membro)? identidade = ocorrencia is null ? null : (ocorrencia.GrupoCodigo, ocorrencia.MembroId);
        return _valores.GravarAsync(linha, valor, definicao, municipio, cancellationToken, identidade);
    }

    /// <summary>
    /// O município na forma que se grava: só o código no rascunho, e o código com o nome conferido no que foi enviado. A forma
    /// trocada é defeito de quem chama, e não resposta do candidato.
    /// </summary>
    private static (string Codigo, string? Rotulo) MunicipioGravavel(ConteudoParaGravar conteudo, string dadoCodigo, JsonElement valor) =>
        ValorDeMunicipio.TentarLer(valor, out string codigo, out string? rotulo) && (rotulo is not null) == conteudo.MunicipioComNome
            ? (codigo, rotulo)
            : throw new InvalidOperationException(
                $"A resposta de '{dadoCodigo}' da inscrição {conteudo.InscricaoId} não tem a forma de município que se grava {(conteudo.MunicipioComNome ? "no que foi enviado" : "no rascunho")}.");
}

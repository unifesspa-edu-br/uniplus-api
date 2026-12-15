namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using System.Globalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os motivos de decisão que a leitura do documento adotou como escolha do processo, e a origem que liga cada um à posição em que veio
/// e guarda as partes que a leitura recusou: a chave de fase ou de etapa que o documento não declara, o motivo que o catálogo não
/// conhece e a repetição do mesmo motivo no mesmo lugar e tipo de decisão. O motivo desativado no catálogo entra na escolha, e quem a
/// confere o recusa, como na tela.
/// </summary>
internal sealed record MotivosLidos(IReadOnlyList<MotivoEscolhidoComOrigem> Escolhidos, OrigemNoDocumento Origem);

/// <summary>
/// Lê cada motivo na ordem enviada. A chave de uma fase ou etapa que a leitura recusou deixa o motivo fora sem causa nova, porque a
/// causa é da parte recusada; a recusa de um motivo aponta o campo dele pela posição enviada, a repetição aponta a segunda
/// ocorrência, e nenhuma mensagem repete texto digitado.
/// </summary>
internal static class LeituraDosMotivosDoDocumento
{
    internal const string Lista = "motivosDeDecisao";

    internal static MotivosLidos Ler(
        DeclaracoesDoDocumento declaracoes, CadastrosCitadosNoDocumento cadastros, FasesLidas fases, EtapasLidas etapas, int numeroDaVersaoQueNasce,
        IReadOnlyList<MotivoNoDocumento>? mantidos = null)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(cadastros);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);

        LugaresDosMotivos lugares = LugaresDosMotivos.De(fases, etapas);
        MotivoConferido[] conferidos = [.. declaracoes.MotivosDeDecisao
            .OrderBy(static motivo => motivo.PosicaoNoDocumento)
            .Select(motivo => new MotivoConferido(motivo, lugares.Resolver(motivo), cadastros))];

        return Reunir(conferidos, numeroDaVersaoQueNasce, mantidos ?? []);
    }

    // A primeira ocorrência fica; só a repetição de um motivo que de resto entraria é recusada.
    private static MotivosLidos Reunir(MotivoConferido[] conferidos, int numeroDaVersaoQueNasce, IReadOnlyList<MotivoNoDocumento> mantidos)
    {
        List<MotivoNoDocumento> vistos = [.. mantidos];
        (MotivoConferido Motivo, FieldError?[] Causas)[] julgados =
            [.. conferidos.Select(c => (c, new[] { c.Lugar.Causa, c.CausaDoCodigo, c.CausaDaRepeticao(vistos) }))];
        List<ParteRecusada> recusadas =
            [.. julgados.SelectMany(static j => j.Causas.OfType<FieldError>().Select(causa => new ParteRecusada(Lista, null, j.Motivo.Motivo.PosicaoNoDocumento, causa)))];
        List<(MotivoEscolhidoComOrigem Item, int Posicao)> adotados =
            [.. julgados.Where(static j => j.Motivo.PodeEntrar && j.Causas.All(static causa => causa is null))
                .Select(j => (j.Motivo.Escolha(numeroDaVersaoQueNasce), j.Motivo.Motivo.PosicaoNoDocumento))];

        return Lidos(adotados, recusadas);
    }

    // A posição canônica da lista é a da exportação, que é a que a recusa da escolha aponta.
    private static MotivosLidos Lidos(List<(MotivoEscolhidoComOrigem Item, int Posicao)> adotados, List<ParteRecusada> recusadas) => new(
        [.. adotados.Select(static par => par.Item)],
        OrigemNoDocumento.DaLista(
            Lista,
            adotados,
            static escolha => OrdemDosMotivosNaExportacao.Ordenar(escolha, static m => m.Escolhido.Tipo, static m => m.Escolhido.Codigo.Valor, static m => m.Escolhido.Lugar),
            recusadas));

    internal static string Campo(MotivoNoDocumento motivo, string campo) => $"{Item(motivo)}/{campo}";

    internal static string Item(MotivoNoDocumento motivo) =>
        string.Create(CultureInfo.InvariantCulture, $"/{Lista}/{motivo.PosicaoNoDocumento}");
}

/// <summary>Um motivo do documento com o lugar que ele cita e o motivo do catálogo que ele escolhe, ainda sem a conferência da repetição.</summary>
internal sealed record MotivoConferido(MotivoNoDocumento Motivo, LugarLido Lugar, MotivoDoCatalogoCitado? Catalogo)
{
    internal MotivoConferido(MotivoNoDocumento motivo, LugarLido lugar, CadastrosCitadosNoDocumento cadastros)
        : this(motivo, lugar, NoCatalogo(motivo, cadastros))
    {
    }

    internal bool PodeEntrar => Lugar.Lugar is not null && Catalogo is not null;

    internal FieldError? CausaDoCodigo =>
        Catalogo is null && Motivo is { TipoDeDecisaoCodigo: not null, Codigo: not null }
            ? new FieldError(
                LeituraDosMotivosDoDocumento.Campo(Motivo, "codigo"),
                new DomainError(MotivoDeDecisaoErrorCodes.NaoEncontrado, "O motivo não existe no catálogo para o tipo de decisão informado; troque-o antes de publicar."))
            : null;

    internal FieldError? CausaDaRepeticao(List<MotivoNoDocumento> vistos)
    {
        if (!PodeEntrar) return null;
        bool repetido = vistos.Exists(anterior => MudancaNosMotivos.MesmaIdentidade(anterior, Motivo));
        vistos.Add(Motivo);
        return repetido
            ? new FieldError(
                LeituraDosMotivosDoDocumento.Item(Motivo),
                new DomainError(MotivoDeDecisaoErrorCodes.JaEscolhido, "O motivo já foi escolhido neste mesmo lugar e tipo de decisão; a repetição não vale."))
            : null;
    }

    // O processo dono da escolha só existe depois de aplicada a configuração: aqui ela vive em memória, sem dono.
    internal MotivoEscolhidoComOrigem Escolha(int numeroDaVersaoQueNasce)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.DoCatalogo(Catalogo!);

        return new(MotivoDeDecisaoDoProcesso.Copiar(Guid.Empty, Lugar.Lugar!, origem, numeroDaVersaoQueNasce, Motivo.JustificativaDaInclusao), origem);
    }

    private static MotivoDoCatalogoCitado? NoCatalogo(MotivoNoDocumento motivo, CadastrosCitadosNoDocumento cadastros) =>
        motivo is { TipoDeDecisaoCodigo: { } tipo, Codigo: { } codigo } && cadastros.MotivosDeDecisao.TryGetValue((tipo, codigo), out MotivoDoCatalogoCitado? achado)
            ? achado
            : null;
}

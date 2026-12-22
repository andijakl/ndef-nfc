import { NdefRecord, TypeNameFormatType } from './NdefRecord.js';

export class NdefMessage {
    /**
     * @param {NdefRecord[]} [records]
     */
    constructor(records) {
        /** @type {NdefRecord[]} */
        this._records = records || [];
    }

    /** @returns {NdefRecord[]} */
    get records() {
        return this._records;
    }

    /** @param {NdefRecord} record */
    push(record) {
        if (record) {
            this._records.push(record);
        }
    }

    clear() {
        this._records = [];
    }

    /** @returns {number} */
    get length() {
        return this._records.length;
    }

    /**
     * Parses a raw NDEF message.
     * @param {Uint8Array | ArrayBuffer | DataView | number[]} input Raw bytes of the NDEF message.
     * @returns {NdefMessage}
     */
    static fromByteArray(input) {
        const bytes = toUint8Array(input);
        const message = new NdefMessage();
        const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
        // First record and collected payloads of a chunked record
        let chunkedRecord = null;
        let chunks = [];
        let offset = 0;
        while (offset < bytes.length) {
            // Record layout: flags | type length | payload length (1 or 4 bytes) | [id length] | type | [id] | payload
            const flags = bytes[offset++];
            const tnf = flags & 0x07;
            const cf = (flags & 0x20) !== 0;
            const sr = (flags & 0x10) !== 0;
            const il = (flags & 0x08) !== 0;

            const headerLength = 1 + (sr ? 1 : 4) + (il ? 1 : 0);
            if (offset + headerLength > bytes.length) {
                throw new Error("Invalid NDEF message: record header exceeds message length");
            }
            const typeLength = bytes[offset++];
            let payloadLength;
            if (sr) {
                payloadLength = bytes[offset++];
            } else {
                payloadLength = view.getUint32(offset, false);
                offset += 4;
            }
            const idLength = il ? bytes[offset++] : 0;

            if (offset + typeLength + idLength + payloadLength > bytes.length) {
                throw new Error("Invalid NDEF message: record exceeds message length");
            }
            const type = bytes.slice(offset, offset + typeLength);
            offset += typeLength;
            const id = bytes.slice(offset, offset + idLength);
            offset += idLength;
            const payload = bytes.slice(offset, offset + payloadLength);
            offset += payloadLength;

            if (chunkedRecord) {
                // Middle or last chunk
                if (tnf !== TypeNameFormatType.Unchanged) {
                    throw new Error("Invalid NDEF message: chunked record is not complete");
                }
                chunks.push(payload);
                if (!cf) {
                    chunkedRecord.setPayload(concat(chunks));
                    message.push(chunkedRecord);
                    chunkedRecord = null;
                }
            } else if (cf) {
                // First chunk: contains type and id of the record
                chunkedRecord = new NdefRecord(tnf, type, null, id);
                chunks = [payload];
            } else {
                message.push(new NdefRecord(tnf, type, payload, id));
            }

            if ((flags & 0x40) !== 0) { // ME flag
                break;
            }
        }
        if (chunkedRecord) {
            throw new Error("Invalid NDEF message: chunked record is not complete");
        }
        return message;
    }

    /**
     * Serializes the message to raw NDEF bytes.
     * @returns {Uint8Array}
     */
    toByteArray() {
        const count = this._records.length;
        if (count === 0) {
            return new NdefMessage([new NdefRecord()]).toByteArray();
        }

        let buffer = new Uint8Array();
        for (let i = 0; i < count; i++) {
            const record = this._records[i];
            // The fields can be null if they have been cleared
            const type = record.getType() ?? [];
            const id = record.getId() ?? [];
            const payload = record.getPayload() ?? [];
            if (type.length > 255 || id.length > 255) {
                throw new Error("Type and ID of an NDEF record can have a maximum of 255 bytes");
            }
            let flags = record.getTypeNameFormat();

            if (i === 0) flags |= 0x80; // MB
            if (i === count - 1) flags |= 0x40; // ME

            const sr = payload.length < 256;
            if (sr) flags |= 0x10;

            const il = id.length > 0;
            if (il) flags |= 0x08;

            const typeLength = type.length;
            const payloadLength = payload.length;
            const idLength = id.length;

            const header = new Uint8Array(2 + (sr ? 1 : 4) + (il ? 1 : 0) + typeLength + idLength);
            const dataView = new DataView(header.buffer);
            let offset = 0;

            dataView.setUint8(offset++, flags);
            dataView.setUint8(offset++, typeLength);

            if (sr) {
                dataView.setUint8(offset++, payloadLength);
            } else {
                dataView.setUint32(offset, payloadLength, false);
                offset += 4;
            }

            if (il) {
                dataView.setUint8(offset++, idLength);
            }

            header.set(type, offset);
            offset += typeLength;

            if (il) {
                header.set(id, offset);
            }

            const newBuffer = new Uint8Array(buffer.length + header.length + payloadLength);
            newBuffer.set(buffer);
            newBuffer.set(header, buffer.length);
            newBuffer.set(payload, buffer.length + header.length);
            buffer = newBuffer;
        }

        return buffer;
    }
}

/**
 * @param {Uint8Array[]} parts
 * @returns {Uint8Array}
 */
function concat(parts) {
    const result = new Uint8Array(parts.reduce((length, part) => length + part.length, 0));
    let offset = 0;
    for (const part of parts) {
        result.set(part, offset);
        offset += part.length;
    }
    return result;
}

/**
 * @param {Uint8Array | ArrayBuffer | DataView | number[]} input
 * @returns {Uint8Array}
 */
function toUint8Array(input) {
    if (input instanceof Uint8Array) {
        return input;
    }
    if (ArrayBuffer.isView(input)) {
        return new Uint8Array(input.buffer, input.byteOffset, input.byteLength);
    }
    if (input instanceof ArrayBuffer) {
        return new Uint8Array(input);
    }
    return Uint8Array.from(input);
}
